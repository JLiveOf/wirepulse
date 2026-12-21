using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using System.Diagnostics;
using System.Text.Json;
namespace WirePulse;

public sealed partial class App : Application
{
    readonly BluetoothReceiver bluetooth = new();
    DispatcherTimer? splashTimer; WelcomeSound? splashSound;
    bool pendingDesktopEditor;
    WelcomeWindow? welcome; bool welcomePending; readonly WelcomeState welcomeState=new();
    UpdateRelease? pendingUpdate;UpdatePrompt? updatePrompt;
    Settings settings = null!; readonly Spectrum spectrum = new(); MediaService media = null!; AudioCapture audio = null!; SettingsWindow? panel; EditorWindow? editor; Window? screenProbe; readonly List<Surface> walls = [];
    readonly Dictionary<string, Settings> profiles = [], available = []; DispatcherTimer? maintenance; TrayIcon? tray; bool audioPaused,polling, quitting, rebuilding, lastIndependent; DateTime lastStatus = DateTime.MinValue; double lastCpu, lastUserCpu, lastWall; double cpuPercent, userCpuPercent;
    sealed class Surface(Window window, WallpaperView view, string name, double hz, PixelRect bounds) { public Window Window = window; public WallpaperView View = view; public string Name = name; public double Hz = hz; public FramePacer Pacer = new();public RenderStatistics Updates=new(); public PixelRect Bounds = bounds; public bool Active = true, Scheduled, Covered, IndependentClock; public WindowsFrameTimer? Timer; public double Target;public string SuspensionReason=""; }
    public override void Initialize() { Styles.Add(new FluentTheme()); Styles.Add(new Avalonia.Markup.Xaml.Styling.StyleInclude(new Uri("avares://WirePulse/")){Source=new Uri("avares://Avalonia.Controls.ColorPicker/Themes/Fluent/Fluent.xaml")}); RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Dark; }
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime life)
        {
            life.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            if (Program.Option("--visual-layout") is string visualLayout)
            {
                var testSettings = new Settings("visual-layout-qa") { Ephemeral = true };
                testSettings.Reset(false);
                var directory = Directory.CreateTempSubdirectory("wirepulse-visual-");
                LayoutPackage.Import(visualLayout, directory.FullName).Apply(testSettings);
                var view = new WallpaperView(testSettings, spectrum, new MediaService(testSettings));
                var window = new Window { Title = "WirePulse visual QA", Width = 960, Height = 540,
                    CanResize = false, Content = view };
                var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
                var clock = Stopwatch.StartNew();
                timer.Tick += (_, _) => view.Advance(clock.Elapsed.TotalSeconds);
                window.Closed += (_, _) => { timer.Stop(); life.Shutdown(); };
                window.Show();
                timer.Start();
                base.OnFrameworkInitializationCompleted();
                return;
            }
#if WINDOWS
            if(Program.Args.Contains("--experience-self-test")){TestNativeExperience(life);base.OnFrameworkInitializationCompleted();return;}
            if(Program.Option("--windows-fps-test-output") is string fpsOutput){RunWindowsFrameLimitTest(life,fpsOutput);base.OnFrameworkInitializationCompleted();return;}
            if(Program.Args.Contains("--windows-video-test")){WindowsVideoTest.Run(life);base.OnFrameworkInitializationCompleted();return;}
            if(Program.Option("--winui-editor-test-output") is string editorTestOutput){RunWindowsEditorTest(life,editorTestOutput);base.OnFrameworkInitializationCompleted();return;}
#endif
            if(Program.Args.Contains("--welcome-smoke-test")){WelcomeSmoke.Run(life);base.OnFrameworkInitializationCompleted();return;}
            if(Program.Args.Contains("--widget-smoke-test")){WidgetSmoke.Run(life);base.OnFrameworkInitializationCompleted();return;}if(Program.Args.Contains("--renderer-smoke-test")){RendererSmoke.Run(life);base.OnFrameworkInitializationCompleted();return;} settings = new();if(!settings.HasSaved)settings.Scene=SceneDocument.CreateDefault();UpdateService.Current.Available+=release=>Dispatcher.UIThread.Post(()=>{pendingUpdate=release;OfferPendingUpdate();});if(!Program.Args.Any(a=>a.StartsWith("--")&&a is not("--autostart" or "--no-settings"))&&!welcomeState.NeedsSetup(settings.StartupAsked)&&!welcomeState.NeedsNews(UpdateService.NewsIdentity))_=Task.Run(async()=>{await Task.Delay(5000);await UpdateService.Current.CheckAsync();}); media = new(settings, BluetoothTrack); spectrum.TempoTrack=()=>media.Current; spectrum.EstimateBpm=settings.EstimateBpm;spectrum.UseCiderBpm=settings.UseCiderBpm;spectrum.TempoPulses=settings.TempoPulses;spectrum.BassPulses=settings.BassPulses;audio = CreateAudioCapture(); audioPaused = Program.SafeMode; if (!audioPaused) audio.Start();
            // The wallpaper HWND is reparented under Explorer. Keep a top-level
            // HWND to receive session messages even when settings are closed.
            Window? sessionWindow = null;
            if (OperatingSystem.IsWindows() && Program.ConfirmWindowsSessionEnd is { } confirmSessionEnd)
            {
                sessionWindow = new Window { ShowInTaskbar = false, ShowActivated = false };
                Win32Properties.AddWndProcHookCallback(sessionWindow, (IntPtr hwnd,uint message,IntPtr wParam,IntPtr lParam,ref bool handled) =>
                {
                    const uint QueryEndSession = 0x11, EndSession = 0x16;
                    if (message == QueryEndSession)
                    {
                        handled = true;
                        return new IntPtr(1);
                    }
                    if (message == EndSession && wParam != IntPtr.Zero)
                    {
                        // Persist the clean exit before returning to Windows.
                        confirmSessionEnd();
                        Program.RestartRequested = false;
                        Dispatcher.UIThread.Post(() => life.Shutdown());
                        handled = true;
                    }
                    return IntPtr.Zero;
                });
            }
            life.Exit += (_, _) => { sessionWindow?.Close(); quitting = true; CloseObsOutput(); splashTimer?.Stop();splashSound?.Dispose(); maintenance?.Stop(); foreach (var wall in walls) { wall.Active = false; wall.Timer?.Dispose(); wall.View.Dispose(); } audio.Dispose(); bluetooth.Dispose(); tray?.Dispose(); screenProbe?.Close(); };
            var menu = new NativeMenu(); var show = new NativeMenuItem(L10n.Text("Ajustes de WirePulse")); show.Click += (_, _) => ShowSettings(); menu.Add(show); var edit=new NativeMenuItem(L10n.Text("Editar escritorio…"));edit.Click+=(_,_)=>ShowEditor(settings,null);if (!Program.SafeMode) menu.Add(edit);
            var pause = new NativeMenuItem(L10n.Text("Pausar / reanudar animación")); pause.Click += (_, _) => { settings.Paused = !settings.Paused; foreach (var p in profiles.Values) p.Paused = settings.Paused; }; menu.Add(pause);
            var exit = new NativeMenuItem(L10n.Text("Salir")); exit.Click += (_, _) => life.Shutdown(); menu.Add(exit);
            tray = new TrayIcon { Icon = new WindowIcon(Path.Combine(AppContext.BaseDirectory, "Assets", OperatingSystem.IsWindows()?"HibikiTray.png":"WirePulse.png")), ToolTipText = "WirePulse", Menu = menu, IsVisible = true }; tray.Clicked += (_, _) => ShowSettings(); TrayIcon.SetIcons(this, new TrayIcons { tray });
            if (Program.SafeMode)
            {
                Program.Singleton?.Listen(_ => Dispatcher.UIThread.Post(ShowSettings));
                Dispatcher.UIThread.Post(ShowSettings);
                base.OnFrameworkInitializationCompleted();
                return;
            }
            screenProbe = new Window(); screenProbe.Screens.Changed += (_, _) => { if (!quitting) Dispatcher.UIThread.Post(CreateWalls); }; lastIndependent = settings.IndependentDisplays; CreateWalls();
            if(OperatingSystem.IsLinux()&&Program.Option("--gtk-ui-test-output")!=null)ShowLinuxSettings();
            settings.Changed += () => { ApplyAudioSettings(); if (lastIndependent != settings.IndependentDisplays) { lastIndependent = settings.IndependentDisplays; if (lastIndependent) foreach (var key in profiles.Keys.ToArray()) { if (!profiles[key].HasSaved) profiles[key] = new Settings(key, settings); profiles[key].Save(); } CreateWalls(); } };
            Program.Singleton?.Listen(edit => Dispatcher.UIThread.Post(edit ? RequestDesktopEditor : ShowSettings)); bool onboarding=!Program.Args.Any(a=>a.StartsWith("--")&&a is not("--autostart" or "--no-settings"))&&welcomeState.NeedsSetup(settings.StartupAsked); bool news=!Program.Args.Any(a=>a.StartsWith("--")&&a is not("--autostart" or "--no-settings"))&&welcomeState.NeedsNews(UpdateService.NewsIdentity); bool splash=!Program.Args.Any(a=>a.StartsWith("--")&&a is not("--autostart" or "--no-settings"))&&welcomeState.ShowOnStartup;if(Program.Args.Contains("--edit-desktop"))RequestDesktopEditor();else if(splash||onboarding)QueueWelcome(onboarding,news);else {
                if(!Program.Args.Any(a=>a.StartsWith("--")&&a is not("--autostart" or "--no-settings")))BetaNotice();
                if(news)ShowWelcome(false);else if (!Program.Args.Contains("--no-settings")) ShowSettings();
            }
            maintenance = new DispatcherTimer(TimeSpan.FromSeconds(1), DispatcherPriority.Background, Maintain); maintenance.Start(); Maintain(null, EventArgs.Empty);

            if (double.TryParse(Program.Option("--probe-seconds"), out var seconds)) { var stop = new DispatcherTimer { Interval = TimeSpan.FromSeconds(seconds) }; stop.Tick += (_, _) => { WriteStatus(); if (Program.Option("--render-output") is string output && walls.Count > 0) { var view = walls[0].View; using var bitmap = new Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize((int)view.Bounds.Width, (int)view.Bounds.Height)); bitmap.Render(view); bitmap.Save(output, new Avalonia.Media.Imaging.PngBitmapEncoderOptions()); } life.Shutdown(); }; stop.Start(); }
        }
        base.OnFrameworkInitializationCompleted();
    }
    bool BluetoothListening => OperatingSystem.IsWindows() && bluetooth.State.ConnectedId.Length>0;
    Track? BluetoothTrack()
    {
        var current = bluetooth.State;
        if (!current.Enabled || !BluetoothListening && current.Source.Length==0) return null;
        if (current.Track is { } track) return track;
        var name = current.Devices.FirstOrDefault(device=>device.Id==current.ConnectedId)?.Name;
        return new Track("Bluetooth", string.IsNullOrWhiteSpace(name)
            ? L10n.Text("Audio Bluetooth")
            : string.Format(L10n.Text("Audio de {0}"), name.Trim()));
    }
    AudioCapture CreateAudioCapture()=>new(spectrum,settings.FocusMusicAudio,
        ()=>media.Current.Provider,()=>{
            var state=bluetooth.State;
            if(!OperatingSystem.IsWindows())return state.Source;
            return state.Devices.FirstOrDefault(d=>d.Id==state.ConnectedId)?.Name ?? "";
        });
    void ApplyAudioSettings()
    {
        spectrum.EstimateBpm=settings.EstimateBpm;spectrum.UseCiderBpm=settings.UseCiderBpm;spectrum.TempoPulses=settings.TempoPulses;spectrum.BassPulses=settings.BassPulses;
        if(audioPaused||audio.Focused==(settings.FocusMusicAudio))return;
        audio.Dispose();spectrum.Reset();audio=CreateAudioCapture();audio.Start();
    }
    void OfferPendingUpdate(){if(welcomePending||welcome!=null||pendingUpdate==null||updatePrompt!=null||editor!=null||ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime life||life.Windows.OfType<StartupPrompt>().Any(w=>w.IsVisible))return;var release=pendingUpdate;pendingUpdate=null;
if(ShowNativeUpdate(release))return;
updatePrompt=new UpdatePrompt(release,()=>life.Shutdown());updatePrompt.Closed+=(_,_)=>updatePrompt=null;updatePrompt.Show();}
    void ShowTutorialCompletion(PixelRect screen)
    {
        if(quitting||splashTimer!=null)return;
        var view=walls.FirstOrDefault(w=>w.Bounds==screen)?.View;
        if(view==null)return;
        string caption=L10n.Text("Buen trabajo, disfruta de WirePulse");
        var elapsed=Stopwatch.StartNew();
        splashSound=new();splashSound.Play();
        view.SetDesktopSplash(0,caption);
        splashTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(16)};
        splashTimer.Tick+=(_,_)=>{
            if(walls.Any(w=>ReferenceEquals(w.View,view))&&elapsed.Elapsed.TotalSeconds<WelcomeWindow.IntroDuration)
            {
                view.SetDesktopSplash(elapsed.Elapsed.TotalSeconds,caption);
                return;
            }
            splashTimer.Stop();splashTimer=null;splashSound?.Dispose();splashSound=null;
            if(walls.Any(w=>ReferenceEquals(w.View,view)))view.SetDesktopSplash(null);
        };
        splashTimer.Start();
    }

    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
    static extern int MessageBoxW(IntPtr owner,string text,string title,uint flags);
    static void BetaNotice()
    {
        if(!OperatingSystem.IsWindows() || !(UpdateService.BuildVersion.StartsWith("6.0.0-exp.") || UpdateService.BuildVersion.Contains("-beta.")))return;
        MessageBoxW(IntPtr.Zero,L10n.Text("Esto es una versión beta de WirePulse. Carece de las optimizaciones y el control de calidad de las versiones estables, por lo que ve con pies de plomo y reporta a GitHub cada error que encuentres. De verdad, sería una ayuda genial."),"WirePulse · Beta",0x00010030);
    }

    void QueueWelcome(bool initialSetup,bool news)
    {
        welcomePending=true;
        var elapsed=Stopwatch.StartNew();
        splashSound=new();splashSound.Play();
        foreach(var wall in walls)wall.View.SetDesktopSplash(0);
        splashTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(16)};
        splashTimer.Tick+=(_,_)=>{
            double time=elapsed.Elapsed.TotalSeconds;
            if(time<WelcomeWindow.IntroDuration){foreach(var wall in walls)wall.View.SetDesktopSplash(time);return;}
            splashTimer.Stop();splashTimer=null;splashSound?.Dispose();splashSound=null;
            foreach(var wall in walls)wall.View.SetDesktopSplash(null);
            welcomePending=false;
            if(quitting)return;
            BetaNotice();
            if(initialSetup||news)ShowWelcome(initialSetup);
            else if(!Program.Args.Contains("--no-settings")&&!Program.Args.Contains("--autostart"))ShowSettings();
            OfferPendingUpdate();
        };
        splashTimer.Start();
    }
    public void ShowReleaseNotes(){if(welcome!=null||welcomePending){ShowSettings();return;}
        if(ShowNativeExperience(false,true))return;
        welcome=new WelcomeWindow(false,false,true,"stable",(_,_,_,_,_,_)=>null,initialSetup:false,showNews:true,skipIntro:true);welcome.Closed+=(_,_)=>welcome=null;welcome.Show();welcome.ShowNews(false);welcome.Activate();
    }
    internal void ShowFallbackGuide(Settings target){
        if(welcome!=null){welcome.Activate();return;}
        var guide=new WelcomeWindow(false,false,true,"stable",(_,_,_,_,_,_)=>null,
            initialSetup:false,preferences:welcomeState,startWithLayout:true,
            onLayoutChoice:(clean,tour)=>Dispatcher.UIThread.Post(()=>CompleteLayoutChoice(target,clean,tour,false)));
        welcome=guide;
        guide.Closed+=(_,_)=>welcome=null;
        guide.Show();
        guide.Activate();
    }
    void ShowWelcome(bool initialSetup=true){
        if(ShowNativeExperience(initialSetup,welcomeState.NeedsNews(UpdateService.NewsIdentity)))return;
bool showingNews=welcomeState.NeedsNews(UpdateService.NewsIdentity);var registration=new StartupRegistration();welcome=new WelcomeWindow(registration.Enabled,registration.PriorityEnabled,UpdateService.Current.Preferences.Automatic,UpdateService.Current.Preferences.Channel,(enabled,priority,automatic,channel,pauseFullscreen,pauseMaximized)=>{try{if(enabled&&priority)registration.SetPriority(true);else registration.SetEnabled(enabled);UpdateService.Current.Configure(channel:channel,automatic:automatic);settings.SuspendFullscreen=pauseFullscreen;settings.SuspendMaximized=pauseMaximized;settings.StartupAsked=true;settings.Save();return null;}catch(Exception e){return "No se pudieron guardar los ajustes iniciales: "+e.Message;}},initialSetup:initialSetup,showOnStartup:welcomeState.ShowOnStartup,saveSplash:value=>{welcomeState.ShowOnStartup=value;welcomeState.Complete(UpdateService.InstalledVersion);},showNews:showingNews,acknowledgeNews:()=>welcomeState.CompleteNews(UpdateService.NewsIdentity),skipIntro:true,pauseFullscreen:settings.SuspendFullscreen,pauseMaximized:settings.SuspendMaximized,preferences:welcomeState,onLayoutChoice:initialSetup?(clean,tour)=>Dispatcher.UIThread.Post(()=>CompleteLayoutChoice(settings,clean,tour,true)):null);welcome.Closed+=(_,_)=>{bool done=welcome?.Configured==true;welcome=null;if(done){_=UpdateService.Current.CheckAsync();}else if(!initialSetup&&!showingNews&&!Program.Args.Contains("--no-settings")&&!Program.Args.Contains("--autostart"))ShowSettings();OfferPendingUpdate();};welcome.Show();welcome.Activate();}
    void ShowSettings() {if(OperatingSystem.IsLinux()&&ShowLinuxSettings())return; if(welcomePending)return; if(welcome!=null){welcome.Activate();return;}
#if WINDOWS
        if(ShowWindowsSettings())return;
#endif
        if (panel == null) { panel = new SettingsWindow(settings, spectrum, media, () => audio.Status, available, () => string.Join("\n", walls.Select(w => w.Covered ? $"{w.Name}: pausado por {w.SuspensionReason}" : $"{w.Name}: {w.View.Statistics.Fps:F0} FPS de dibujo / objetivo {w.Target:F0} · {w.View.Statistics.DrawMs:F2} ms · {w.View.Statistics.Backend}")),edit:(target,selected)=>ShowEditor(target,null,false,display:selected),canTransferLayout:()=>editor==null,layoutSize:target=>walls.FirstOrDefault(w=>ReferenceEquals(w.View.Configuration,target))?.View.Bounds.Size??walls.FirstOrDefault()?.View.Bounds.Size??new Size(1920,1080),toggleAudio:()=>{if(!audioPaused){audio.Dispose();audioPaused=true;}else{audio=CreateAudioCapture();audio.Start();audioPaused=false;}},restart:()=>{Program.RestartRequested=true;(ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.Shutdown();}); panel.Closed += (_, _) => panel = null; } panel.Show(); panel.Activate(); }
    void RequestDesktopEditor()
    {
        if(welcomePending||welcome!=null||walls.Count==0){pendingDesktopEditor=true;return;}
        pendingDesktopEditor=false;ShowEditor(settings,null);
    }
    void ShowEditor(Settings target,string? selected) => ShowEditor(target,selected,false);
    internal void ShowEditor(Settings target,string? selected,bool tutorial,bool clean=false,string? display=null) { if(resettingEverything||welcomePending)return; if(welcome!=null){welcome.Activate();return;} if(settings.IndependentDisplays&&ReferenceEquals(target,settings))target=walls.FirstOrDefault()?.View.Configuration??target; if(editor!=null){editor.Activate();return;}var wall=walls.FirstOrDefault(w=>w.Name==display&&ReferenceEquals(w.View.Configuration,target))??walls.FirstOrDefault(w=>ReferenceEquals(w.View.Configuration,target))??walls.FirstOrDefault();if(wall==null||screenProbe==null)return;var screen=screenProbe.Screens.All.FirstOrDefault(s=>s.Bounds==wall.Bounds);if(screen==null)return;editor=new EditorWindow(target,spectrum,media,wall.Bounds,screen.Scaling,wall.Name,selected,tutorial,clean,wall.View);var editing=editor;if(settings.IndependentDisplays&&!tutorial)editing.SetTransferTargets(walls.Where(w=>w!=wall).Select(w=>(w.Name,w.View.Configuration,w.View.Bounds.Size)));ApplyMirroredEditor();editor.Closed+=(_,_)=>{editor=null;ApplyMirroredEditor();Maintain(null,EventArgs.Empty);if(editing.TutorialCompleted)ShowTutorialCompletion(editing.EditingScreen);};editor.Show();editor.Activate();
Maintain(null,EventArgs.Empty);
if(editor.WindowsEditorEnabled){
#if WINDOWS
ShowWindowsEditor();
#else
if(OperatingSystem.IsLinux())ShowLinuxEditor();
#endif
}
}
    internal void ChangeDisplayLayoutMode(string mode,string selectedDisplay)
    {
        if (editor != null) throw new InvalidOperationException(L10n.Text("Guarda o cancela el editor antes de cambiar el modo de pantallas."));
        bool independent = mode is "copy" or "empty";
        if (!independent && mode != "merge") throw new ArgumentException("Modo de pantallas desconocido.");
        if (settings.IndependentDisplays == independent || walls.Count == 0) return;

        var primary = walls.FirstOrDefault(w => w.Bounds == screenProbe?.Screens.Primary?.Bounds) ?? walls[0];
        var selected = walls.FirstOrDefault(w => w.Name == selectedDisplay) ?? primary;
        var folder = Path.Combine(Settings.Folder,"LayoutBackups",Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        void Backup(string name,Settings source,Avalonia.Size size) =>
            LayoutPackage.Export(Path.Combine(folder,name+".wirepulse"),source,size);
        Backup("shared",settings,primary.View.Bounds.Size);
        for (int i=0;i<walls.Count;i++)
            Backup($"display-{i+1}",available[walls[i].Name],walls[i].View.Bounds.Size);

        if (independent)
        {
            foreach (var wall in walls)
            {
                var layout = LayoutPackage.Create(settings,wall.View.Bounds.Size);
                if (mode == "empty" && wall != primary)
                {
                    layout.Scene.Items.Clear();
                    layout.Scene.Items.Add(new SceneItem { Kind="background",Name=L10n.Text("Fondo"),BackgroundMode="desktop",Width=1,Height=1 });
                }
                layout.Apply(available[wall.Name]);
            }
        }
        else
        {
            LayoutPackage.Create(available[selected.Name],selected.View.Bounds.Size).Apply(settings);
        }
        settings.IndependentDisplays=independent;
        settings.Save();
    }
    void ApplyMirroredEditor()
    {
        if(editor is not {} editing || screenProbe is null)return;
        var screens = editing.InTutorial ? []
            : (from screen in screenProbe.Screens.All
               join wall in walls on screen.Bounds equals wall.Bounds
               where screen.Bounds!=editing.EditingScreen && (!settings.IndependentDisplays || editing.TransferPreview(wall.Name)!=null)
               select (screen.Bounds,screen.Scaling,wall.Name)).ToArray();
        editing.SetSecondaryCanvases(screens,spectrum,media,bounds=>walls.FirstOrDefault(w=>w.Bounds==bounds)?.View);
    }
    void CloseWalls()
    {
        DetachObsSource();
        foreach(var wall in walls){wall.Active=false;wall.Window.Close();wall.View.Dispose();}
        walls.Clear();
    }
    void CreateWalls()
    {
        if (rebuilding || quitting || resettingEverything || screenProbe == null) return; rebuilding = true; try
        {
            CloseWalls(); available.Clear(); int index = 0;
            foreach (var screen in screenProbe.Screens.All)
            {
                string key = screen.DisplayName ?? ("Pantalla " + (++index)); if (available.ContainsKey(key)) key += " " + (++index); if (!profiles.TryGetValue(key, out var profile)) { profile = new Settings(key, settings); profiles[key] = profile; }
                available[key] = profile;
                var view = new WallpaperView(settings.IndependentDisplays ? profile : settings, spectrum, media); var window = new Window { Title = L10n.Text("WirePulse Desktop"), WindowDecorations = WindowDecorations.None, ShowInTaskbar = false, CanResize = false, WindowStartupLocation = WindowStartupLocation.Manual, Position = screen.Bounds.Position, Width = screen.Bounds.Width / screen.Scaling, Height = screen.Bounds.Height / screen.Scaling, Background = Brushes.Black, Content = view, ShowActivated = false }; var surface = new Surface(window, view, key, DisplayTiming.RefreshRate(screen.Bounds), screen.Bounds); walls.Add(surface);
                window.Closed += (_, _) => { surface.Active = false; surface.Timer?.Dispose(); }; window.Opened += (_, _) => { try { var handle = window.TryGetPlatformHandle() ?? throw new Exception("No existe ventana nativa"); view.UsePresenter(DesktopHost.Attach(handle.Handle, screen.Bounds.Width, screen.Bounds.Height, screen.Bounds.X, screen.Bounds.Y)); Schedule(surface); } catch (Exception e) { Console.Error.WriteLine(e); (ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.Shutdown(1); } }; window.Show();
            }
            ApplyMirroredEditor();
            AttachObsSource();
            panel?.RefreshDisplays();
        }
        finally { rebuilding = false; }
    }
    void Schedule(Surface surface)
    {
        if (surface.Scheduled || surface.Covered || !surface.Active || quitting) return;
        surface.Scheduled = true;

        void Tick()
        {
            surface.Scheduled = false;
            if (!surface.Active || surface.Covered || quitting) return;
            var settings = surface.View.Configuration;
            double target = settings.On("unlimitedfps") ? surface.Hz : Math.Min(surface.Hz, Math.Clamp(settings.N("fps"), 15, 360));
            if (settings.RenderProfile == "Ligero") target = Math.Min(target, 60);
            if (settings.Paused) target = Math.Min(target, 15);
            if (settings.Scene == null && !surface.View.HasAnimatedMedia && !settings.On("sphere") &&
                !settings.On("spectrum") && !settings.On("bgshow")) target = 4;
            surface.Target = target;
            surface.View.SetFrameLimit(target, surface.IndependentClock);
            double now = Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;
            if (surface.Pacer.Due(now, target))
            {
                long began = Stopwatch.GetTimestamp();
                surface.View.Advance(now);
                surface.Updates.Record(Stopwatch.GetElapsedTime(began).TotalMilliseconds);
            }
            Schedule(surface);
        }

        if (OperatingSystem.IsWindows())
        {
            surface.Timer ??= new WindowsFrameTimer(Tick);
            double now = Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;
            surface.IndependentClock = surface.Timer.Arm(surface.Pacer.SecondsUntilNext(now));
            if (surface.IndependentClock) return;
        }
        surface.Window.RequestAnimationFrame(_ => Tick());
    }
    readonly FluencyHistory fluencyHistory = new();
    int? fluencyRating;
    string fluencyDisplays = "";
    void SampleFluency()
    {
        var active = walls.Where(w=>!w.Covered && !w.View.Configuration.Paused && w.Target>0 && w.View.MeasuresContinuousDrawing).ToArray();
        string signature = string.Join("|",active.Select(w=>$"{w.Bounds}:{w.Target}"));
        if (signature != fluencyDisplays) fluencyHistory.Sample(null);
        fluencyDisplays = signature;
        fluencyRating = fluencyHistory.Sample(active.Length==0 ? null :
            active.Min(w=>w.View.Statistics.Fps * 60 / Math.Min(60,w.Target)));
    }

    async void Maintain(object? sender, EventArgs e)
    {if(resettingEverything)return;OfferPendingUpdate();
        DesktopHost.ReconcileCinnamonDesktop();
        MaintainNativeExperience();
        if(pendingDesktopEditor&&!quitting&&!welcomePending&&welcome==null)RequestDesktopEditor();
        if (quitting) return; foreach (var w in walls) { w.Hz=DisplayTiming.RefreshRate(w.Bounds); try{if(w.View.Presenter==null)w.View.UsePresenter(DesktopHost.EnsurePresentation(w.Window.TryGetPlatformHandle()?.Handle??IntPtr.Zero));}catch(Exception error){Trace.WriteLine(error);}w.SuspensionReason=DisplayTiming.CoverageReason(w.Bounds,w.View.Configuration.SuspendFullscreen,w.View.Configuration.SuspendMaximized);
if(editor!=null&&(editor.EditingScreen==w.Bounds||(!editor.InTutorial&&(!settings.IndependentDisplays||editor.TransferPreview(w.Name)!=null))))w.SuspensionReason="editor de escritorio";
if (ReferenceEquals(w, obsSource) && w.SuspensionReason != "editor de escritorio") w.SuspensionReason = "";
w.Covered=w.SuspensionReason.Length>0;w.View.Suspend(w.Covered); if (!w.Covered) Schedule(w); if (!w.Covered) w.View.Adapt(w.Target > 0 ? w.Target : 60); }
        if (OperatingSystem.IsWindows() && walls.Any(w => !DesktopHost.Alive(w.Window.TryGetPlatformHandle()?.Handle ?? IntPtr.Zero))) CreateWalls();
        SampleFluency();
        if ((DateTime.UtcNow - lastStatus).TotalSeconds >= 2) { lastStatus = DateTime.UtcNow; QueueStatus(); }
        if (polling) return; polling = true; try { await bluetooth.Refresh(); if (!quitting) ApplyAudioSettings(); await Task.Run(media.Poll); } catch (Exception error) { Trace.WriteLine(error); } finally { polling = false; }
    }
    Task statusWrite = Task.CompletedTask;

    void QueueStatus()
    {
        // Only one snapshot may be in flight, even when disk writes stall.
        if (resettingEverything || !statusWrite.IsCompleted) return;
        WriteStatus(CaptureReportSample());
    }

    void WriteStatus(string? sample = null) { try { var s = spectrum.Snapshot(); using var process = Process.GetCurrentProcess(); double now = Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency, cpu = process.TotalProcessorTime.TotalSeconds; double userCpu = process.UserProcessorTime.TotalSeconds;
        if (now > lastWall && lastWall > 0) {
            double scale = 100 / (now - lastWall) / Environment.ProcessorCount;
            cpuPercent = Math.Max(0, (cpu - lastCpu) * scale);
            userCpuPercent = Math.Clamp((userCpu - lastUserCpu) * scale, 0, cpuPercent);
        }
        lastUserCpu = userCpu; lastWall = now; lastCpu = cpu; var path = Program.Option("--probe-output") ?? Path.Combine(Settings.Folder, "status.json"); var json = JsonSerializer.Serialize(new { engineRequested=RenderEngines.Requested,rendererRequested=GraphicsBackend.Requested,rendererActive=GraphicsBackend.PlatformBackend,audio = audio.Status, rate = s.SampleRate, fft = s.FftSize, peak = s.PeakHz,beat=s.Beat,bpm=s.Bpm,beatConfidence=s.BeatConfidence, frames = s.Frames, age = s.Age, bands = s.Bands, renderFrames = walls.Sum(w => w.View.Frames), provider = media.Current.Provider, title = Program.Option("--probe-output") is not null && Program.Option("--probe-seconds") is not null ? media.Current.Title : null, media = media.Status, processCpuPercent = cpuPercent, workingSetMiB = process.WorkingSet64 / 1048576d, widgetSnapshotsReused=HtmlWidget.ReusedSnapshots,imageFrameBudgetBytes=ImageFrames.FrameBudgetBytes,imageTextureBudgetBytes=ImageFrames.TextureBudgetBytes,cachedGifBytes=ImageFrames.CachedFrameBytes, retainedImageTextureBudgetBytes=ImageFrames.CachedTextureBytes, displays = walls.Select(w => new { name = w.Name,engine=w.View.EngineStatus, refreshHz = w.Hz, targetFps = w.Target,scheduledFps=w.Covered?0:w.Updates.Fps, updateCpuMs=w.Updates.DrawMs,updateIntervalsMs=w.Updates.IntervalReport(),drawIntervalsMs=w.View.Statistics.IntervalReport(), nativeRequests=w.View.Statistics.Requests, nativeAttempts=w.View.Statistics.Attempts, nativeTextureMisses=w.View.Statistics.Unavailable, frameClock=w.IndependentClock?"Win32":"Avalonia", renderedFps = w.Covered ? 0 : w.View.Statistics.Fps, drawMs = w.View.Statistics.DrawMs, objects=w.View.ObjectStatistics, backend = w.View.Statistics.Backend,presentation=w.View.Presenter?.Info??DesktopHost.PresentationInfo(w.Window.TryGetPlatformHandle()?.Handle??IntPtr.Zero), profile = w.View.Configuration.RenderProfile, suspendedFullscreen = w.Covered,suspensionReason=w.SuspensionReason }) }, new JsonSerializerOptions { WriteIndented = true });
        // Collect UI-owned data above. Only immutable strings cross to the worker.
        void Persist()
        {
            var start = Stopwatch.GetTimestamp();
            try
            {
                if (sample != null) RecoverySession.Append(sample);
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
                File.WriteAllText(path, json);
                var elapsed = Stopwatch.GetElapsedTime(start);
                if (elapsed.TotalMilliseconds >= 500)
                    RecoverySession.Append($"[{DateTime.UtcNow:HH:mm:ss} UTC] diagnostic I/O {elapsed.TotalMilliseconds:F0} ms");
            }
            catch (Exception error) { Trace.WriteLine(error.GetType().Name); }
        }
        // Explicit probes must finish writing before the test process exits.
        if (OperatingSystem.IsWindows() && sample != null && Program.Option("--probe-output") == null)
            statusWrite = Task.Run(Persist);
        else Persist();
    } catch (Exception error) { Trace.WriteLine(error.GetType().Name); } }
}
