using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.VisualTree;
using WirePulse;

Environment.SetEnvironmentVariable("WIREPULSE_LANGUAGE",args.Contains("--english")?"en":"es");
var snapshots=args.Contains("--snapshots");AppBuilder.Configure<App>().UseHeadless(new AvaloniaHeadlessPlatformOptions{UseHeadlessDrawing=!snapshots}).UseSkia().SetupWithoutStarting();
var id="ui-test-"+Guid.NewGuid();var root=new Settings(id){IndependentDisplays=true};var left=new Settings(id+"left",root);var right=new Settings(id+"right",root);
var displays=new Dictionary<string,Settings>{{"Left",left},{"Right",right}};
var startupFolder=Path.Combine(Path.GetTempPath(),"wirepulse-ui-startup-"+Guid.NewGuid());
int restarts=0;var window=new SettingsWindow(root,new Spectrum(),new MediaService(root),()=>"Fixture",displays,startupFactory:()=>new StartupRegistration("/tmp/WirePulse",startupFolder,windows:false),windowsGraphics:true,restart:()=>restarts++);
window.Show();Avalonia.Threading.Dispatcher.UIThread.RunJobs();if(snapshots){using var shot=new Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize(960,760));shot.Render(window);shot.Save("settings-editor.png", new Avalonia.Media.Imaging.PngBitmapEncoderOptions());}
var groups=window.GetVisualDescendants().OfType<ListBox>().First(x=>x.ItemsSource!.Cast<object>().Contains("Conexiones de terceros"));
var expectedGroups=new[]{"Audio","Conexiones de terceros","Rendimiento","Inicio","Zona de peligro"};
if(!groups.ItemsSource!.Cast<object>().Select(x=>x.ToString()).SequenceEqual(expectedGroups))throw new Exception("Settings category list differs from the supported pages");
foreach(var category in expectedGroups){groups.SelectedItem=category;Avalonia.Threading.Dispatcher.UIThread.RunJobs();if(!window.GetVisualDescendants().OfType<TextBlock>().Any(x=>x.Text==L10n.Text(category)))throw new Exception("Settings page missing "+category);}
Console.WriteLine("PASS settings categories");
groups.SelectedItem="Rendimiento";Avalonia.Threading.Dispatcher.UIThread.RunJobs();
var mode=window.GetVisualDescendants().OfType<CheckBox>().First(x=>x.Content?.ToString()==L10n.Text("Ajustar cada pantalla de forma independiente"));if(mode.IsChecked!=true)throw new Exception("Settings did not reflect the confirmed independent display mode");
var selector=window.GetVisualDescendants().OfType<ComboBox>().First(x=>x.ItemsSource!.Cast<object>().Contains("Right"));selector.SelectedItem="Right";Avalonia.Threading.Dispatcher.UIThread.RunJobs();
var profile=window.GetVisualDescendants().OfType<ComboBox>().First(x=>x.ItemsSource!.Cast<object>().Contains("Ligero"));profile.SelectedItem="Ligero";Avalonia.Threading.Dispatcher.UIThread.RunJobs();if(right.RenderProfile!="Ligero"||left.RenderProfile!="Automático"||root.RenderProfile!="Automático"||new Settings(id+"right",root).RenderProfile!="Ligero")throw new Exception("Editing one display changed another");
Console.WriteLine("PASS independent display performance settings");groups.SelectedItem="Rendimiento";Avalonia.Threading.Dispatcher.UIThread.RunJobs();var graphics=window.GetVisualDescendants().OfType<ComboBox>().First(x=>x.ItemsSource!.Cast<object>().Contains("Vulkan"));graphics.SelectedItem="OpenGL";Avalonia.Threading.Dispatcher.UIThread.RunJobs();if(root.WindowsRenderer!="OpenGL"||new Settings(id).WindowsRenderer!="OpenGL"||right.WindowsRenderer!=GraphicsBackend.Default)throw new Exception("Graphics choice must persist globally even while editing one display");var apply=window.GetVisualDescendants().OfType<Button>().First(b=>b.Content?.ToString()==L10n.Text("Aplicar y reiniciar"));apply.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));if(restarts!=1)throw new Exception("Graphics restart was not requested");Console.WriteLine("PASS graphics selection persists globally; restart is explicit");
groups.SelectedItem="Inicio";Avalonia.Threading.Dispatcher.UIThread.RunJobs();var start=window.GetVisualDescendants().OfType<CheckBox>().First(x=>x.Content?.ToString()==L10n.Text("Abrir WirePulse al iniciar sesión"));start.IsChecked=true;if(!root.StartupAsked||!File.Exists(Path.Combine(startupFolder,"wirepulse.desktop")))throw new Exception("Startup settings did not enable consented registration");start.IsChecked=false;if(File.Exists(Path.Combine(startupFolder,"wirepulse.desktop")))throw new Exception("Startup settings did not remove registration");Directory.Delete(startupFolder,true);Console.WriteLine("PASS startup settings enable/disable without changing this computer's login items");
int decision=-1;var consent=new StartupPrompt(value=>{decision=value?1:0;return null;});consent.Show();Avalonia.Threading.Dispatcher.UIThread.RunJobs();var no=consent.GetVisualDescendants().OfType<Button>().First(b=>b.Content?.ToString()==L10n.Text("Ahora no"));no.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));if(decision!=0||consent.IsVisible)throw new Exception("Decline did not close startup prompt without enabling it");Console.WriteLine("PASS startup dialog honours decline");
// The welcome flow must preserve choices, keep cancellation unacknowledged and run again on updates.
var welcomeFile=Path.Combine(Path.GetTempPath(),"wirepulse-welcome-test-"+Guid.NewGuid(),"welcome.json");var welcomeState=new WelcomeState(welcomeFile);if(!welcomeState.Needs("4.1.1"))throw new Exception("Fresh welcome was skipped");if(WelcomeWindow.IntroDuration<6.1||WelcomeWindow.IntroDuration>6.2)throw new Exception("Splash timing does not match the new sound");welcomeState.Complete("4.1.1");welcomeState.ShowOnStartup=true;if(welcomeState.Needs("4.1.1")||!new WelcomeState(welcomeFile).ShowOnStartup)throw new Exception("Splash preference lost completed version");welcomeState.ShowOnStartup=false;if(welcomeState.Needs("4.1.1"))throw new Exception("Disabling splash lost completed version");int welcomeSaves=0;
var welcome=new WelcomeWindow(true,false,false,"beta",(start,priority,automatic,channel,fullscreen,maximized)=>{if(!start||automatic||channel!="beta"||fullscreen||!maximized)throw new Exception("Welcome reset existing choices");welcomeSaves++;welcomeState.Complete("4.1.1");return null;},playSound:false,pauseFullscreen:false,pauseMaximized:true);welcome.Show();Avalonia.Threading.Dispatcher.UIThread.RunJobs();if(welcome.Width!=620||welcome.Height!=640||welcome.Phase!=WelcomePhase.Setup)throw new Exception("Setup did not open at its final size");if(snapshots){using var shot=new Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize(620,640));shot.Render(welcome);shot.Save("welcome-setup.png", new Avalonia.Media.Imaging.PngBitmapEncoderOptions());}var getStarted=welcome.GetVisualDescendants().OfType<Button>().Single(b=>b.Content?.ToString()==L10n.Text("Empezar"));getStarted.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));if(welcomeSaves!=1||welcome.IsVisible||!welcome.Configured||welcomeState.Needs("4.1.1")||!welcomeState.Needs("4.1.2"))throw new Exception("Welcome completion/version tracking failed");
var cancelledWelcome=new WelcomeWindow(false,false,true,"stable",(_,_,_,_,_,_)=>throw new Exception("Close saved welcome"),playSound:false);cancelledWelcome.Show();cancelledWelcome.Close();if(cancelledWelcome.Configured)throw new Exception("Closing acknowledged welcome");
var failedWelcome=new WelcomeWindow(false,false,true,"stable",(_,_,_,_,_,_)=>"Fixture save failed",playSound:false);failedWelcome.Show();failedWelcome.GetVisualDescendants().OfType<Button>().Single(b=>b.Content?.ToString()==L10n.Text("Empezar")).RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));if(!failedWelcome.IsVisible||failedWelcome.Configured)throw new Exception("Failed settings save dismissed welcome");failedWelcome.Close();var daily=new WelcomeWindow(false,false,true,"stable",(_,_,_,_,_,_)=>throw new Exception("Daily launch saved initial settings"),playSound:false,initialSetup:false);daily.Show();if(daily.IsVisible||daily.Configured)throw new Exception("Daily launch opened a welcome window");Directory.Delete(Path.GetDirectoryName(welcomeFile)!,true);Console.WriteLine("PASS full-size welcome, wallpaper-only splash flow, versioned news, preserved choices, cancellation and save failure");
// Fresh setup leads into news in the same window; updates never save setup choices again.
void WelcomeClick(WelcomeWindow owner,string text){owner.GetVisualDescendants().OfType<Button>().Single(b=>b.Content?.ToString()==L10n.Text(text)).RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));Avalonia.Threading.Dispatcher.UIThread.RunJobs();}
var newsFolder=Path.Combine(Path.GetTempPath(),"wirepulse-news-test-"+Guid.NewGuid());var newsState=new WelcomeState(Path.Combine(newsFolder,"welcome.json"));if(!newsState.NeedsSetup()||!newsState.NeedsNews("4.4.0")||newsState.NeedsSetup(true))throw new Exception("Fresh or legacy setup detection failed");int setupSaved=0;
var firstRun=new WelcomeWindow(false,false,true,"stable",(_,_,_,_,_,_)=>{setupSaved++;return null;},playSound:false,showNews:true,saveSplash:b=>{newsState.ShowOnStartup=b;newsState.Complete("4.4.0");},acknowledgeNews:()=>newsState.CompleteNews("4.4.0"));firstRun.Show();Avalonia.Threading.Dispatcher.UIThread.RunJobs();firstRun.ShowSetup(false);if(firstRun.Phase!=WelcomePhase.Setup)throw new Exception("Fresh setup was skipped");WelcomeClick(firstRun,"Continuar");if(!firstRun.IsVisible||firstRun.Phase!=WelcomePhase.News||setupSaved!=1||newsState.NeedsSetup()||!newsState.NeedsNews("4.4.0"))throw new Exception("Setup did not continue into unacknowledged release notes");WelcomeClick(firstRun,"Continuar");if(firstRun.IsVisible||!firstRun.NewsAcknowledged||newsState.NeedsNews("4.4.0")||!newsState.NeedsNews("4.4.1"))throw new Exception("News acknowledgement is not version-specific");
var updateNews=new WelcomeWindow(false,false,false,"beta",(_,_,_,_,_,_)=>throw new Exception("Update repeated setup"),playSound:false,initialSetup:false,showNews:true,acknowledgeNews:()=>newsState.CompleteNews("4.4.1"),preferences:newsState);updateNews.Show();Avalonia.Threading.Dispatcher.UIThread.RunJobs();if(updateNews.Phase!=WelcomePhase.News||updateNews.Width!=620||updateNews.Height!=640)throw new Exception("Update did not open directly at full size");if(snapshots){using var shot=new Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize(620,640));shot.Render(updateNews);shot.Save("whats-new.png", new Avalonia.Media.Imaging.PngBitmapEncoderOptions());}WelcomeClick(updateNews,"Silenciar canción de What's New");if(!new WelcomeState(Path.Combine(newsFolder,"welcome.json")).NewsMusicMuted)throw new Exception("News mute was not persisted");WelcomeClick(updateNews,"Activar canción de What's New");if(newsState.NewsMusicMuted)throw new Exception("News unmute was not persisted");WelcomeClick(updateNews,"Continuar");if(newsState.NeedsNews("4.4.1"))throw new Exception("Update notes were not acknowledged");Directory.Delete(newsFolder,true);
var guidePreferences=new WelcomeState(Path.Combine(newsFolder,"guide.json"));
(bool Clean,bool Tour)? guideDecision=null;
var guide=new WelcomeWindow(false,false,false,"stable",(_,_,_,_,_,_)=>null,
 playSound:false,initialSetup:false,preferences:guidePreferences,startWithLayout:true,
 onLayoutChoice:(clean,tour)=>guideDecision=(clean,tour));
guide.Show();Avalonia.Threading.Dispatcher.UIThread.RunJobs();
if(guide.Phase!=WelcomePhase.Layout)throw new Exception("Guide did not open on the layout choices");
WelcomeClick(guide,"Silenciar canción de inicio");
void PickLayout(string name){
 var tile=guide.GetVisualDescendants().OfType<Button>().Single(
  button=>Avalonia.Automation.AutomationProperties.GetName(button)==L10n.Text(name));
 tile.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
 Avalonia.Threading.Dispatcher.UIThread.RunJobs();
}
PickLayout("Por defecto");
if(guide.Phase!=WelcomePhase.Tour)throw new Exception("The first layout did not open the tour choice");
WelcomeClick(guide,"Atrás");
if(guide.Phase!=WelcomePhase.Layout)throw new Exception("Back did not return to the layout choice");
PickLayout("Limpio");
WelcomeClick(guide,"Activar canción de inicio");
WelcomeClick(guide,"Sí, hazme un tour");
if(guideDecision!=(true,true)||guide.IsVisible||guidePreferences.SetupMusicMuted||guidePreferences.NewsMusicMuted)
 throw new Exception("Guide choice or song preference did not survive navigation");
Directory.Delete(newsFolder,true);
Console.WriteLine("PASS layout choice, Back, startup song preference and tutorial handoff");
var sequence=new MusicSequence([1,2,3,4],[5,6,7,8]);var samples=new byte[40];sequence.Read(samples,0,11);sequence.Read(samples,11,29);for(int i=0;i<samples.Length;i++)if(samples[i]!=(i<4?i+1:5+(i-4)%4))throw new Exception("Intro/loop boundary added a gap or replayed the intro");sequence.Muted=true;sequence.Read(samples,0,3);if(samples.Take(3).Any(x=>x!=0))throw new Exception("Music mute failed");sequence.Muted=false;sequence.Read(samples,0,1);if(samples[0]!=8)throw new Exception("Unmuting restarted music");
foreach(string part in new[]{"intro","loop"}){var pcm=MusicSequence.Load(Path.Combine(AppContext.BaseDirectory,"Assets","Setup-"+part+".wav"));if(pcm.rate!=48000||pcm.channels!=2||pcm.pcm.Length!=32*48000*4)throw new Exception("Welcome music asset format or duration changed");}
if(WhatsNewContent.Current.Features.Length is <1 or >8||WhatsNewContent.Current.Version!=UpdateService.BuildVersion)throw new Exception("Wrong bundled release notes");Console.WriteLine("PASS fresh setup → news, direct update news, acknowledgement, mute and uninterrupted intro/loop PCM");
window.Close();
foreach(var key in new[]{id,id+"left",id+"right"}){var hash=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(key)))[..16];File.Delete(Path.Combine(Settings.Folder,"display-"+hash+".json"));}

// Exercise actual pointer routing, rather than reproducing the editor's drag calculations.
var scene=new SceneDocument{Items=[new SceneItem{Kind="image",X=.1,Y=.1,Width=.2,Height=.2,KeepAspect=false}]};
var canvas=new EditorCanvas(()=>scene){Snapping=false};var editorHost=new Window{Width=1000,Height=600,Content=canvas};editorHost.Show();Avalonia.Threading.Dispatcher.UIThread.RunJobs();
var dragStart=scene.Items[0].Bounds(canvas.Bounds.Size).Center;editorHost.MouseDown(dragStart,Avalonia.Input.MouseButton.Left);editorHost.MouseMove(dragStart+new Vector(75,40));editorHost.MouseUp(dragStart+new Vector(75,40),Avalonia.Input.MouseButton.Left);Avalonia.Threading.Dispatcher.UIThread.RunJobs();
var moved=scene.Items[0].Bounds(canvas.Bounds.Size);if(Math.Abs(moved.X-175)>1||Math.Abs(moved.Y-100)>1)throw new Exception("Pointer drag did not move image independently");
var handle=moved.BottomRight;editorHost.MouseDown(handle,Avalonia.Input.MouseButton.Left);editorHost.MouseMove(handle+new Vector(50,30));editorHost.MouseUp(handle+new Vector(50,30),Avalonia.Input.MouseButton.Left);Avalonia.Threading.Dispatcher.UIThread.RunJobs();if(Math.Abs(scene.Items[0].Bounds(canvas.Bounds.Size).Width-250)>1)throw new Exception("Pointer resize failed");
var unrotated=scene.Items[0].Bounds(canvas.Bounds.Size);
var grip=new Point(unrotated.Center.X,unrotated.Top-23);
var quarterTurn=SceneGeometry.Rotate(grip,unrotated.Center,90);
editorHost.MouseDown(grip,Avalonia.Input.MouseButton.Left);editorHost.MouseMove(quarterTurn);
editorHost.MouseUp(quarterTurn,Avalonia.Input.MouseButton.Left);
if(Math.Abs(scene.Items[0].Rotation-90)>.01||scene.Items[0].Bounds(canvas.Bounds.Size)!=unrotated)
    throw new Exception("Rotation grip changed the position/size or missed the angle");
Console.WriteLine("PASS actual rotation grip pointer drag preserves bounds");
canvas.Snapping=true;
var rightGrip=quarterTurn;
var nearGuide=SceneGeometry.Rotate(rightGrip,unrotated.Center,13);
editorHost.MouseDown(rightGrip,Avalonia.Input.MouseButton.Left);editorHost.MouseMove(nearGuide);
editorHost.MouseUp(nearGuide,Avalonia.Input.MouseButton.Left);
if(Math.Abs(scene.Items[0].Rotation-105)>.01)throw new Exception("Rotation grip did not snap to a 15 degree guide");

var before=scene.Items[0].Clone();scene.Items[0].Locked=true;editorHost.MouseDown(moved.Center,Avalonia.Input.MouseButton.Left);editorHost.MouseMove(moved.Center+new Vector(100,100));editorHost.MouseUp(moved.Center+new Vector(100,100),Avalonia.Input.MouseButton.Left);if(scene.Items[0].X!=before.X)throw new Exception("Locked image moved");editorHost.Close();
var rect=new Rect(390,100,200,100);var snapped=SceneGeometry.Move(rect,new Vector(7,0),new Size(1000,600),[],true);var free=SceneGeometry.Move(rect,new Vector(7,0),new Size(1000,600),[],false);if(snapped.Rect.Center.X!=500||free.Rect.X!=397)throw new Exception("Optional screen-center snapping failed");Console.WriteLine("PASS actual pointer drag/resize, locked objects and optional snapping");
var preview=right.Preview();preview.Scene=SceneDocument.Migrate(right,new Size(1920,1080));var originalX=right.N("sphereX");preview.Scene.Items[1].X=.2;preview.Set("sphereX",3d);if(right.Scene!=null||right.N("sphereX")!=originalX)throw new Exception("Draft edited original preferences");var duplicate=preview.Scene.Items[1].Clone();duplicate.Style["wirecolor"]=System.Text.Json.Nodes.JsonValue.Create("#00ff00");if(preview.Scene.Items[1].Style["wirecolor"]?.ToString()=="#00ff00")throw new Exception("Duplicate shares mutable style");Console.WriteLine("PASS legacy migration, cancelled draft isolation and deep-copy object styles");
var fixture=Path.Combine(AppContext.BaseDirectory,"fixtures","disposal.gif");using(var image=new ImageFrames(fixture)){if(!image.Animated)throw new Exception("GIF was decoded as a static image");using var bitmap=new SkiaSharp.SKBitmap(16,16);using var drawing=new SkiaSharp.SKCanvas(bitmap);SkiaSharp.SKColor Pixel(int x){drawing.Clear(SkiaSharp.SKColors.Transparent);image.Draw(drawing,new SkiaSharp.SKRect(0,0,16,16));return bitmap.GetPixel(x,8);}if(Pixel(12).Red<200)throw new Exception("GIF first frame incorrect");image.Update(.11,false);if(Pixel(12).Blue<200||Pixel(2).Alpha!=0)throw new Exception("GIF disposal/transparency incorrect");image.Update(.11,true);if(Pixel(12).Blue<200)throw new Exception("Paused GIF advanced");image.Update(.11,false);if(Pixel(12).Green<200)throw new Exception("GIF third frame incorrect");image.Update(.11,false);if(Pixel(12).Red<200)throw new Exception("GIF loop incorrect");}Console.WriteLine("PASS animated GIF frames, transparency disposal, pause and looping");
var splashSettings=root.Preview();
splashSettings.Scene=new SceneDocument{Items=[
 new SceneItem{Kind="background",BackgroundMode="custom"},
 new SceneItem{Kind="text",Name="Center",X=.35,Y=.33,Width=.3,Height=.34},
 new SceneItem{Kind="text",Name="Side",X=.01,Y=.01,Width=.1,Height=.1},
 new SceneItem{Kind="text",Name="Hidden",Visible=false},
 new SceneItem{Kind="orb",Name="Edge of message",X=.78,Y=.43,Width=.1,Height=.1}]};
using(var splashView=new WallpaperView(splashSettings,new Spectrum(),new MediaService(root))){
 var host=new Window{Width=800,Height=600,Content=splashView};host.Show();Avalonia.Threading.Dispatcher.UIThread.RunJobs();
 var layer=splashView.GetVisualDescendants().OfType<SceneLayer>().Single();var nodes=layer.Children.OfType<SceneNode>().ToArray();
 splashView.SetDesktopSplash(.7);
 if(!splashView.SplashActive||!nodes[0].IsVisible||nodes[1].IsVisible||!nodes[2].IsVisible||nodes[3].IsVisible)
  throw new Exception("Desktop intro did not isolate the center or preserve the background");
 splashView.SetDesktopSplash(null);
 if(splashView.SplashActive||!nodes[1].IsVisible||nodes[3].IsVisible)throw new Exception("Desktop intro did not restore object state");
 splashView.SetDesktopSplash(2,L10n.Text("Buen trabajo, disfruta de WirePulse"));
 if(!nodes[0].IsVisible||nodes[1].IsVisible||!nodes[2].IsVisible||nodes[3].IsVisible||nodes[4].IsVisible)
  throw new Exception("Tutorial message did not hide the objects in its wider center area");
 splashView.SetDesktopSplash(null);
 if(!nodes[1].IsVisible||nodes[3].IsVisible||!nodes[4].IsVisible)
  throw new Exception("Tutorial message did not restore object visibility");
 host.Close();
}
Console.WriteLine("PASS desktop splash preserves background, peripheral and hidden object state");

static void WaitForEditorClose(Window editor)
{
    if (!editor.IsVisible)
        return;

    using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
    void Closed(object? sender, EventArgs args) => timeout.Cancel();
    editor.Closed += Closed;
    try
    {
        Avalonia.Threading.Dispatcher.UIThread.MainLoop(timeout.Token);
    }
    finally
    {
        editor.Closed -= Closed;
    }
    if (editor.IsVisible)
        throw new TimeoutException("The editor did not close after its desktop transition.");
}
var testSettings=root.Preview();testSettings.Scene=new SceneDocument{Items=[new SceneItem{Kind="text",Name="Texto de prueba",Text="Hola",X=.1,Y=.1,Width=.2,Height=.2}]};var editWindow=new EditorWindow(testSettings,new Spectrum(),new MediaService(root),new PixelRect(0,0,1000,600),1,"Fixture");editWindow.Show();Avalonia.Threading.Dispatcher.UIThread.RunJobs();if(snapshots){using var shot=new Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize(1000,600));shot.Render(editWindow);shot.Save("canvas-editor.png", new Avalonia.Media.Imaging.PngBitmapEncoderOptions());}var editCanvas=editWindow.GetVisualDescendants().OfType<EditorCanvas>().Single();editCanvas.SelectedId=testSettings.Scene.Items[0].Id;editWindow.Select(editCanvas.SelectedId);void Click(Window owner,string label){label=L10n.Text(label);if(!owner.GetVisualDescendants().OfType<Button>().Any(b=>b.Content?.ToString()==label)){foreach(var expander in owner.GetVisualDescendants().OfType<Expander>())expander.IsExpanded=true;Avalonia.Threading.Dispatcher.UIThread.RunJobs();}var button=owner.GetVisualDescendants().OfType<Button>().First(b=>b.Content?.ToString()==label);button.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));Avalonia.Threading.Dispatcher.UIThread.RunJobs();}
Click(editWindow,"Invertir a la izquierda");Click(editWindow,"Invertir arriba");
if(testSettings.Scene.Items[0].FlipX||testSettings.Scene.Items[0].FlipY)throw new Exception("Mirroring changed persisted scene before Save");
Click(editWindow,"Duplicar");if(testSettings.Scene.Items.Count!=1)throw new Exception("Draft duplicate changed saved scene before Save");Click(editWindow,"↶ Deshacer");Click(editWindow,"↷ Rehacer");Click(editWindow,"Guardar diseño");WaitForEditorClose(editWindow);
var savedLayers = testSettings.Scene.Items;
if (savedLayers.Count != 3 || !savedLayers[0].IsBackground || savedLayers[0].Visible)
    throw new Exception("Legacy layout must gain one hidden base background");
if (savedLayers[1].Id == savedLayers[2].Id || savedLayers.Skip(1).Any(i=>i.Kind!="text"||!i.FlipX||!i.FlipY))
    throw new Exception("Editor save/undo/redo/duplicate failed");Console.WriteLine("PASS complete editor duplicate, undo, redo and explicit Save");
var ownerWindow=new Window();ownerWindow.Show();var cancelled=ColorDialog.Show(ownerWindow,Avalonia.Media.Colors.Red);Avalonia.Threading.Dispatcher.UIThread.RunJobs();var colorWindow=ownerWindow.OwnedWindows.Single();var colorPicker=colorWindow.GetVisualDescendants().OfType<ColorView>().Single();colorPicker.Color=Avalonia.Media.Colors.Blue;Click(colorWindow,"Cancelar");if(cancelled.GetAwaiter().GetResult()!=null)throw new Exception("Cancelled color dialog applied color");var applied=ColorDialog.Show(ownerWindow,Avalonia.Media.Colors.Red);Avalonia.Threading.Dispatcher.UIThread.RunJobs();colorWindow=ownerWindow.OwnedWindows.Single();colorWindow.GetVisualDescendants().OfType<ColorView>().Single().Color=Avalonia.Media.Colors.Blue;Click(colorWindow,"Aplicar color");if(applied.GetAwaiter().GetResult()!=Avalonia.Media.Colors.Blue)throw new Exception("Native color picker didn't apply selection");ownerWindow.Close();Console.WriteLine("PASS visual color picker Apply and Cancel");
var orbSettings=root.Preview();orbSettings.Scene=new SceneDocument{Items=[new SceneItem{Kind="orb",X=.3,Y=.2,Width=.3,Height=.5}]};var orbView=new WallpaperView(orbSettings,new Spectrum(),new MediaService(root));var orbHost=new Window{Width=1000,Height=600,Content=orbView};orbHost.Show();Avalonia.Threading.Dispatcher.UIThread.RunJobs();var orbNode=orbView.GetVisualDescendants().OfType<SceneNode>().Single();var retainedOrb=orbNode.View!;if(retainedOrb.Bounds.Width<=orbNode.Bounds.Width||Math.Abs(retainedOrb.Configuration.N("radius")/100*retainedOrb.Bounds.Height-150)>1)throw new Exception("Orb effect canvas clips deformation or changes nominal radius");orbSettings.Scene.Items[0].X=.4;orbSettings.Save();Avalonia.Threading.Dispatcher.UIThread.RunJobs();if(!ReferenceEquals(orbNode.View,retainedOrb))throw new Exception("Moving orb recreated renderer");orbSettings.Scene.Items[0].X=.9;orbSettings.Scene.Items[0].Rotation=90;orbSettings.Save();Avalonia.Threading.Dispatcher.UIThread.RunJobs();if(retainedOrb.Bounds.Width<=retainedOrb.Bounds.Height||!ReferenceEquals(orbNode.View,retainedOrb))throw new Exception("Offscreen rotated orb clipped in screen coordinates before rotation");for(int n=0;n<30;n++){orbSettings.Scene.Items[0].Style["wirecolor"]=System.Text.Json.Nodes.JsonValue.Create(n%2==0?"#00ff00":"#ff143c");orbSettings.Scene.Items[0].Style["density"]=System.Text.Json.Nodes.JsonValue.Create(24d+n);orbSettings.Scene.Items[0].Opacity=.5+n/100d;orbSettings.Save();Avalonia.Threading.Dispatcher.UIThread.RunJobs();if(!ReferenceEquals(orbNode.View,retainedOrb))throw new Exception("Live properties recreated the visualizer");}orbHost.Close();Console.WriteLine("PASS orb deformation overflow, stable radius and retained renderer while dragging");

var rotatedRect=new Rect(100,100,200,60);var outsideOriginal=new Point(200,210);if(!SceneGeometry.Contains(rotatedRect,90,outsideOriginal)||rotatedRect.Contains(outsideOriginal))throw new Exception("Rotated object hit testing misses visible content");foreach(int handleId in Enumerable.Range(0,8)){var resized=SceneGeometry.ResizeRotated(rotatedRect,new Vector(14,23),handleId,false,37);var anchorBefore=SceneGeometry.Rotate(SceneGeometry.Handles(rotatedRect)[(handleId+4)%8],rotatedRect.Center,37);var anchorAfter=SceneGeometry.Rotate(SceneGeometry.Handles(resized)[(handleId+4)%8],resized.Center,37);if(Math.Sqrt(Math.Pow(anchorAfter.X-anchorBefore.X,2)+Math.Pow(anchorAfter.Y-anchorBefore.Y,2))>.001)throw new Exception("Resizing rotated object moved its opposite anchor");}
if(SceneDocument.Migrate(root,new Size(1000,600)).Items.Any(i=>i.Locked))throw new Exception("Legacy migration forcibly locks objects");Console.WriteLine("PASS rotated visible hit area, anchored resize and user-controlled default locks");

var displayA=new PixelRect(0,0,1920,1080);var workA=new PixelRect(0,0,1920,1040);var displayB=new PixelRect(1920,0,1440,900);var maximizedA=new PixelRect(-8,-8,1936,1056);
if(DisplayTiming.Coverage(displayA,workA,maximizedA,true,true,true,true)!="ventana maximizada"||DisplayTiming.Coverage(displayB,displayB,maximizedA,false,true,true,true)!=""||DisplayTiming.Coverage(displayA,workA,maximizedA,true,true,true,false)!=""||DisplayTiming.Coverage(displayA,workA,new PixelRect(30,30,800,600),true,false,true,true)!=""||DisplayTiming.Coverage(displayA,workA,displayA,true,false,true,false)!="pantalla completa")throw new Exception("Maximized/fullscreen suspension leaks between monitors or ignores preferences");Console.WriteLine("PASS independent maximized/fullscreen coverage, restored windows and disabled suspension preferences");

var reorderSettings=root.Preview();reorderSettings.Scene=new SceneDocument{Items=[new SceneItem{Id="back",Kind="text",Name="Back"},new SceneItem{Id="middle",Kind="text",Name="Middle"},new SceneItem{Id="front",Kind="text",Name="Front"}]};var reorderWindow=new EditorWindow(reorderSettings,new Spectrum(),new MediaService(root),new PixelRect(0,0,1000,600),1,"Layers");reorderWindow.Show();Avalonia.Threading.Dispatcher.UIThread.RunJobs();reorderWindow.ReorderLayer("back","middle",true);Click(reorderWindow,"Guardar diseño");WaitForEditorClose(reorderWindow);
if (reorderSettings.Scene.Items.First().IsBackground == false ||
    string.Join(",",reorderSettings.Scene.Items.Skip(1).Select(i=>i.Id))!="middle,back,front")throw new Exception("Layer drop lost reversed front-to-back order");Console.WriteLine("PASS arbitrary layer insertion saves correct z order without duplicating objects");

var rates=DisplayTiming.ParseLinuxRefresh("DP-1 connected primary 1920x1080+0+0\n   1920x1080  165.00*+ 60.00\nHDMI-1 connected 1440x900-1440+90\n   1440x900 75.00*+ 60.00\nDP-2 disconnected\n   1024x768 60.00*\n");if(rates[new PixelRect(0,0,1920,1080)]!=165||rates[new PixelRect(-1440,90,1440,900)]!=75||rates.Count!=2)throw new Exception("Linux refresh parsing mixed physical displays");Console.WriteLine("PASS independent Linux refresh parsing, negative monitor origins and disconnected outputs");
