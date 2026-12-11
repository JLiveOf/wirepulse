using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
namespace WirePulse;

public sealed class SettingsWindow : Window
{

    Settings current; readonly Settings global; readonly Dictionary<string, Settings> displays;
    readonly StackPanel content = new() { Spacing = 15 }; readonly TextBlock status = new() { TextWrapping = TextWrapping.Wrap }; readonly TextBlock beatText=new(){TextWrapping=TextWrapping.Wrap};readonly TextBlock performanceText = new() { TextWrapping = TextWrapping.Wrap };
    static readonly string[] Categories=["Audio","Conexiones de terceros","Rendimiento","Inicio","Zona de peligro"];
    readonly ListBox groups = new() { ItemsSource = Categories, SelectedIndex = 0, HorizontalAlignment = HorizontalAlignment.Stretch, Margin = new Thickness(0, 0, 0, 15) };
    readonly ComboBox selector = new() { HorizontalAlignment = HorizontalAlignment.Stretch }; readonly CheckBox mode = new() { Content = L10n.Text("Ajustar cada pantalla de forma independiente") };
    readonly TextBlock updateStatus=new(){TextWrapping=TextWrapping.Wrap};readonly MediaService media; readonly Spectrum spectrum; readonly Func<string> audio; readonly DispatcherTimer timer; readonly Func<string>? performance; readonly Func<StartupRegistration> startupFactory;readonly bool windowsGraphics;readonly Action? restart;readonly Action<Settings,string?>? edit;readonly Action? toggleAudio;readonly Func<Settings,Size>? layoutSize;readonly Func<bool>? canTransferLayout;
    public SettingsWindow(Settings settings, Spectrum spectrum, MediaService media, Func<string> audio, Dictionary<string, Settings> displays, Func<string>? performance = null, Func<StartupRegistration>? startupFactory = null,bool? windowsGraphics=null,Action? restart=null,Action<Settings,string?>? edit=null,Action? toggleAudio=null,Func<Settings,Size>? layoutSize=null,Func<bool>? canTransferLayout=null)
    {
        this.canTransferLayout=canTransferLayout;this.layoutSize=layoutSize;this.toggleAudio=toggleAudio;this.edit=edit;this.windowsGraphics=windowsGraphics??OperatingSystem.IsWindows();this.restart=restart;this.startupFactory = startupFactory ?? (() => new StartupRegistration()); this.performance = performance; global = settings; current = settings; this.displays = displays; this.spectrum = spectrum; this.media = media; this.audio = audio;
        Title = L10n.Text("WirePulse · Kaito · Ajustes"); Background=new SolidColorBrush(Color.Parse("#171c25")); Width = 960; Height = 760; MinWidth = 760; MinHeight = 450; Icon = new WindowIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "WirePulse.png"));
        groups.ItemTemplate=new Avalonia.Controls.Templates.FuncDataTemplate<string>((name,_)=>new TextBlock{
            Text=(name=="Zona de peligro"?"⚠  ":"")+L10n.Text(name??"")
        });
        var root=new DockPanel{Margin=new Thickness(20)};
        var sidebar=new DockPanel{Width=185,Margin=new Thickness(0,0,24,0)};
        var actions=new StackPanel{Spacing=5};
        actions.Children.Add(SidebarButton("Apoyar en Ko-fi","kofi",()=>SupportCredits.Current.Open()));
        actions.Children.Add(SidebarButton("Reportar un error en GitHub","github",()=>((App?)Application.Current)?.OpenBugReport()));
        DockPanel.SetDock(actions,Dock.Bottom);sidebar.Children.Add(actions);
        sidebar.Children.Add(groups);
        DockPanel.SetDock(sidebar,Dock.Left);root.Children.Add(sidebar);
        var screens = new StackPanel { Spacing = 8, Margin = new Thickness(0, 0, 0, 15) }; var editButton=new Button{Content=L10n.Text("✥ Editar escritorio…"),HorizontalAlignment=HorizontalAlignment.Stretch};editButton.Click+=(_,_)=>this.edit?.Invoke(current,selector.SelectedItem as string);var transfers=new StackPanel{Orientation=Orientation.Horizontal,Spacing=8};var importLayout=new Button{Content=L10n.Text("Importar layout…")};importLayout.Click+=async(_,_)=>await TransferLayout(true);var exportLayout=new Button{Content=L10n.Text("Exportar layout…")};exportLayout.Click+=async(_,_)=>await TransferLayout(false);transfers.Children.Add(mode);transfers.Children.Add(editButton);transfers.Children.Add(importLayout);transfers.Children.Add(exportLayout);screens.Children.Add(transfers);screens.Children.Add(selector); DockPanel.SetDock(screens, Dock.Top); root.Children.Add(screens);
        var version=new TextBlock{Text="WirePulse "+UpdateService.InstalledVersion,FontSize=12,
            HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,8,0,0),Opacity=.7};
        DockPanel.SetDock(version,Dock.Bottom);root.Children.Add(version);
        root.Children.Add(new ScrollViewer { Content = content, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled }); Content = root;
        groups.SelectionChanged += (_, _) => ShowGroup(); selector.SelectionChanged += (_, _) => { current = global.IndependentDisplays && selector.SelectedItem is string key && displays.TryGetValue(key, out var profile) ? profile : global; ShowGroup(); };
        mode.IsChecked = global.IndependentDisplays; mode.IsCheckedChanged += async (_, _) => await ChangeDisplayMode(); RefreshDisplays();
        timer = new DispatcherTimer(TimeSpan.FromSeconds(1), DispatcherPriority.Background, (_, _) => Refresh()); timer.Start(); Closed += (_, _) => timer.Stop();
    }
    Button SidebarButton(string title,string asset,Action action)
    {
        var row=new Grid{ColumnDefinitions=new ColumnDefinitions("Auto,*")};
        var uri=new Uri($"avares://WirePulse/Assets/support-{asset}.png");
        using var resource=Avalonia.Platform.AssetLoader.Open(uri);
        row.Children.Add(new Image{Width=16,Height=16,Margin=new Thickness(0,0,8,0),
            Source=new Avalonia.Media.Imaging.Bitmap(resource)});
        var label=new TextBlock{Text=L10n.Text(title),TextWrapping=TextWrapping.Wrap};
        Grid.SetColumn(label,1);row.Children.Add(label);
        var button=new Button{Content=row,HorizontalAlignment=HorizontalAlignment.Stretch,HorizontalContentAlignment=HorizontalAlignment.Stretch};
        Avalonia.Automation.AutomationProperties.SetName(button,L10n.Text(title));
        button.Click+=(_,_)=>{try{action();}catch(Exception error){Label(error.Message);}};
        return button;
    }

    async Task ChangeDisplayMode()
    {
        bool independent=mode.IsChecked==true;
        if(independent==global.IndependentDisplays||Application.Current is not App app)return;
        mode.IsChecked=global.IndependentDisplays;
        var dialog=new Window{Title=L10n.Text("Diseño de las pantallas"),Width=480,SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterOwner};
        var panel=new StackPanel{Spacing=16,Margin=new Thickness(20)};
        panel.Children.Add(new TextBlock{Text=L10n.Text(independent?"Elige cómo iniciar las pantallas secundarias. Se guardará una copia de los diseños actuales.":"Usar el diseño de la pantalla seleccionada en todas las pantallas. Se guardará una copia de los diseños actuales."),TextWrapping=TextWrapping.Wrap});
        var actions=new WrapPanel{ItemSpacing=8};
        void Choice(string label,string? choice)
        {
            var button=new Button{Content=L10n.Text(label),IsCancel=choice is null};
            button.Click+=(_,_)=>dialog.Close(choice);
            actions.Children.Add(button);
        }
        Choice("Cancelar",null);
        if(independent)Choice("Empezar vacías","empty");
        Choice(independent?"Copiar diseño":"Usar diseño seleccionado",independent?"copy":"merge");
        panel.Children.Add(actions);
        dialog.Content=panel;
        if(await dialog.ShowDialog<string?>(this) is not {} choice)return;
        try{app.ChangeDisplayLayoutMode(choice,selector.SelectedItem as string ?? "");}
        catch(Exception error){Label(error.Message);}
        RefreshDisplays();
    }
    async Task ConfirmReset(string? category,bool complete=false)
    {
        if(Application.Current is not App app)return;
        string title=complete?"¿Restablecer WirePulse por completo?":category==null?"Restablecer todos los ajustes":"Restablecer ajustes";
        string message=complete?App.FullResetMessage:category==null?App.AllSettingsResetMessage:App.PageResetMessage;
        var dialog=new Window{Title=L10n.Text(title),SizeToContent=SizeToContent.Height,Width=420,WindowStartupLocation=WindowStartupLocation.CenterOwner};
        var panel=new StackPanel{Spacing=16,Margin=new Thickness(20)};
        panel.Children.Add(new TextBlock{Text=L10n.Text(message),TextWrapping=TextWrapping.Wrap});
        var actions=new StackPanel{Orientation=Orientation.Horizontal,Spacing=8};
        var cancel=new Button{Content=L10n.Text("Cancelar"),IsCancel=true};
        var confirm=new Button{Content=L10n.Text(complete?"Restablecimiento completo":"Restablecer")};
        cancel.Click+=(_,_)=>dialog.Close(false);
        confirm.Click+=(_,_)=>dialog.Close(true);
        actions.Children.Add(cancel);actions.Children.Add(confirm);panel.Children.Add(actions);dialog.Content=panel;
        if(!await dialog.ShowDialog<bool>(this))return;
        try{if(complete)await app.ResetEverything();else{app.ResetSettingsOnly(category);ShowGroup();}}
        catch(Exception error){Label(error.Message);}
    }
    async Task TransferLayout(bool import){if(canTransferLayout?.Invoke()==false){Label("Guarda o cancela el editor antes de transferir un layout.");return;}try{var target=current;if(import){var files=await StorageProvider.OpenFilePickerAsync(new Avalonia.Platform.Storage.FilePickerOpenOptions{Title=L10n.Text("Importar layout"),FileTypeFilter=[new(L10n.Text("Layout de WirePulse")){Patterns=["*.wirepulse","*.zip"]}]});if(files.Count==0||!files[0].Path.IsFile)return;var package=await Task.Run(()=>LayoutPackage.Import(files[0].Path.LocalPath));package.Apply(target);ShowGroup();}else{var file=await StorageProvider.SaveFilePickerAsync(new Avalonia.Platform.Storage.FilePickerSaveOptions{Title=L10n.Text("Exportar layout"),SuggestedFileName="WirePulse-layout.wirepulse",FileTypeChoices=[new(L10n.Text("Layout de WirePulse")){Patterns=["*.wirepulse"]}]});if(file==null||!file.Path.IsFile)return;var package=LayoutPackage.Create(target,layoutSize?.Invoke(target)??new Size(1920,1080));await Task.Run(()=>LayoutPackage.Export(file.Path.LocalPath,package));}}catch(Exception e){Label("No se pudo transferir el layout: "+e.Message);}}
    public void RefreshDisplays() { var selected = selector.SelectedItem as string; mode.IsChecked=global.IndependentDisplays; var names=displays.Keys.ToArray(); selector.ItemsSource=names; selector.IsEnabled=names.Length>1; selector.SelectedItem = names.Contains(selected) ? selected : names.FirstOrDefault(); current = global.IndependentDisplays && selector.SelectedItem is string key && displays.TryGetValue(key, out var profile) ? profile : global; ShowGroup(); }
    bool displayedScene;
    void Refresh() { if(displayedScene!=(current.Scene!=null)){ShowGroup();return;}updateStatus.Text=L10n.Text(UpdateService.Current.Status);var s = spectrum.Snapshot(); status.Text = L10n.Text($"{audio()}\n64 bandas · {s.SampleRate:N0} Hz · FFT {s.FftSize} · {(s.FftSize > 0 ? s.SampleRate / (double)s.FftSize : 0):F2} Hz/bin\n{media.Status}\n{performance?.Invoke()}"); performanceText.Text = performance?.Invoke() ?? "";double ciderBpm=PlaybackTempo.FromCider(media.Current);beatText.Text=L10n.Text(ciderBpm>0?$"{ciderBpm:F0} BPM · Cider":s.Age<2&&s.Bpm>0?$"{s.Bpm:F0} BPM estimados":L10n.Text(global.EstimateBpm?"Esperando un ritmo estable":"Estimación de BPM desactivada")); }
    void Label(string text) => content.Children.Add(new TextBlock { Text = L10n.Text(text), TextWrapping = TextWrapping.Wrap });
    void Toggle(string label, bool value, Action<bool> change) { var check = new CheckBox { Content = L10n.Text(label), IsChecked = value }; check.IsCheckedChanged += (_, _) => change(check.IsChecked == true); content.Children.Add(check); }
    void Input(string label, string value, Action<string> change, bool secret = false) { Label(label); var box = new TextBox { Text = value, PasswordChar = secret ? '●' : '\0' }; var saved = value; box.LostFocus += (_, _) => { var next = box.Text ?? ""; if (next != saved) { saved = next; change(next); } }; content.Children.Add(box); }
    void ShowGroup()
    {
        var target=current;displayedScene=target.Scene!=null;
        var wanted=target.Scene==null?Categories:Categories.Where(name=>name is not ("Fondo animado" or "Orbe" or "Espectro" or "Reloj")).ToArray();
        if(!groups.ItemsSource!.Cast<string>().SequenceEqual(wanted)){
            var previous=groups.SelectedItem as string;
            groups.ItemsSource=wanted;groups.SelectedItem=previous!=null&&wanted.Contains(previous)?previous:wanted[0];
        }
        var group = groups.SelectedItem as string ?? "Audio"; content.Children.Clear(); content.Children.Add(new TextBlock{Text=L10n.Text(group),FontSize=26,FontWeight=FontWeight.Bold});
        void ResetButton(string label,string? category,bool complete=false){
            var button=new Button{Content=L10n.Text(label)};
            if(complete){button.Background=new SolidColorBrush(Color.Parse("#AA2535"));button.Foreground=Brushes.White;}
            button.Click+=async(_,_)=>await ConfirmReset(category,complete);
            content.Children.Add(button);
        }
        if(group=="Zona de peligro"){
            Label("Se restablecerán todos los ajustes. Los diseños y archivos se conservan.");
            ResetButton("Restablecer todos los ajustes",null);
            content.Children.Add(new Separator());
            content.Children.Add(new TextBlock{Text=L10n.Text("Elimina los datos de WirePulse"),FontWeight=FontWeight.Bold});
            Label(App.FullResetMessage);
            ResetButton("Restablecimiento completo",null,true);
            return;
        }
        ResetButton("Restablecer ajustes",group);
        if(group=="Inicio"){
            Label("Apoyo");
            var list=new TextBlock{TextWrapping=TextWrapping.Wrap};
            void ShowSupporters(string[] names) =>
                list.Text=names.Length==0?L10n.Text("Aún no hay agradecimientos públicos."):string.Join("\n",names);
            ShowSupporters(SupportCredits.Current.Supporters);
            var credits=new Expander{Header=L10n.Text("Quiénes han apoyado en Ko-fi"),Content=list};
            credits.PropertyChanged+=async (_,change)=>{
                if(change.Property==Expander.IsExpandedProperty&&credits.IsExpanded)
                    ShowSupporters(await SupportCredits.Current.ReadSupportersAsync());
            };
            content.Children.Add(credits);
        }
        if(group is "Orbe" or "Espectro" or "Tarjeta" or "Reloj" or "Fondo animado"){var open=new Button{Content=L10n.Text("Mover, redimensionar o añadir objetos…")};open.Click+=(_,_)=>edit?.Invoke(target,target.Scene?.Items.FirstOrDefault(i=>i.Kind==(group switch{"Orbe"=>"orb","Espectro"=>"spectrum","Tarjeta"=>"card","Reloj"=>"clock",_=>"background"}))?.Id);content.Children.Add(open);}

        if (group == "Inicio") { var guide=new Button{Content=L10n.Text("Guía de personalización")};guide.Click+=(_,_)=>((App?)Application.Current)?.ShowFallbackGuide(current);content.Children.Add(guide);var news=new Button{Content=L10n.Text("¿Qué hay de nuevo?")};news.Click+=(_,_)=>((App?)Application.Current)?.ShowReleaseNotes();content.Children.Add(news);Toggle("Mostrar la splash en cada inicio",new WelcomeState().ShowOnStartup,b=>new WelcomeState().ShowOnStartup=b);Label("Actualizaciones");Toggle("Comprobar al iniciar",UpdateService.Current.Preferences.Automatic,b=>UpdateService.Current.Configure(automatic:b));Label("Canal de actualizaciones");var channel=new ComboBox{ItemsSource=new[]{"Estable","Beta (prereleases)"},ItemTemplate=LocalizedChoices.Template,SelectedIndex=UpdateService.Current.Preferences.Channel=="beta"?1:0,HorizontalAlignment=HorizontalAlignment.Stretch};channel.SelectionChanged+=(_,_)=>UpdateService.Current.Configure(channel:channel.SelectedIndex==1?"beta":"stable");content.Children.Add(channel);var check=new Button{Content=L10n.Text("Comprobar ahora")};check.Click+=async(_,_)=>{check.IsEnabled=false;await UpdateService.Current.CheckAsync(true);check.IsEnabled=true;Refresh();};content.Children.Add(check);content.Children.Add(updateStatus);Label("Idioma");var language=new ComboBox{ItemsSource=new[]{"Idioma del sistema","Español","Inglés"},ItemTemplate=LocalizedChoices.Template,SelectedIndex=Array.IndexOf(new[]{"system","es","en"},L10n.Preference),HorizontalAlignment=HorizontalAlignment.Stretch};language.SelectionChanged+=(_,_)=>{if(language.SelectedIndex>=0)L10n.SetPreference(new[]{"system","es","en"}[language.SelectedIndex]);};content.Children.Add(language);Label("Reinicia WirePulse para aplicar el idioma.");var registration = this.startupFactory(); bool enabled = false; try { enabled = registration.Enabled; } catch { } Toggle("Abrir WirePulse al iniciar sesión", enabled, b => { try { registration.SetEnabled(b); global.StartupAsked = true; global.Save(); ShowGroup(); } catch (Exception e) { Label("No se pudo actualizar el inicio automático: " + e.Message); } }); if (OperatingSystem.IsWindows()) Toggle("Inicio prioritario", registration.PriorityEnabled, b => { try { registration.SetPriority(b); global.StartupAsked=true; global.Save(); ShowGroup(); } catch (Exception e) { Label(e.Message); } }); Label("Se aplica a tu cuenta y a todas las pantallas. Al iniciar sesión el fondo se abre sin mostrar los ajustes."); }
        if(group=="Audio"){Toggle("Centrar la escucha en la app de música",global.FocusMusicAudio,v=>{global.FocusMusicAudio=v;global.Save();});content.Children.Add(beatText);Refresh();}
        if(group=="Fondo animado"&&target.Scene==null){Label("Material");var style=new ComboBox{ItemTemplate=LocalizedChoices.Template,ItemsSource=new[]{"Estrellas","Malla"},SelectedItem=target.BackgroundStyle,HorizontalAlignment=HorizontalAlignment.Stretch};style.SelectionChanged+=(_,_)=>{target.BackgroundStyle=style.SelectedItem?.ToString()??"Estrellas";target.Save();};content.Children.Add(style);content.Children.Add(beatText);Refresh();Label("Sin sonido mantiene la velocidad base. Los beats aceleran el desplazamiento; los BPM se estiman a partir del audio.");}
        if(group=="Reloj"&&target.Scene==null){Label("Fuente del reloj");var fonts=new[]{"System"}.Concat(FontManager.Current.SystemFonts.Select(f=>f.Name)).Distinct().OrderBy(f=>f).ToArray();var picker=new ComboBox{ItemTemplate=LocalizedChoices.Template,ItemsSource=fonts,SelectedItem=target.ClockFont,HorizontalAlignment=HorizontalAlignment.Stretch};picker.SelectionChanged+=(_,_)=>{target.ClockFont=picker.SelectedItem?.ToString()??"System";target.Save();};content.Children.Add(picker);}
        if (group == "Audio") { if(toggleAudio!=null){var capture=new Button{Content=L10n.Text("Activar / detener captura")};capture.Click+=(_,_)=>toggleAudio();content.Children.Add(capture);}Refresh(); content.Children.Add(status); Label("Captura la salida del sistema en memoria. No usa el micrófono ni guarda audio. El espectro cubre desde DC hasta Nyquist; la resolución depende del muestreo real de salida."); }
        if (group == "Conexiones de terceros")
        {
            Label("Cider es una aplicación de terceros. WirePulse no está afiliado a Cider ni a Apple.");
            Label(MediaService.LrclibInstructions); Input("ID público de LRCLIB (opcional)", global.LrclibAppId, s => { global.LrclibAppId = s.Trim(); global.Save(); });
            Label(MediaService.LyricsTokenInstructions); Input("Dirección local de Cider", global.CiderUrl, s => { if (Uri.TryCreate(s, UriKind.Absolute, out var u) && u.IsLoopback && u.Scheme == "http") { if (s != global.CiderUrl) global.CiderToken = ""; global.CiderUrl = s; global.Save(); } }); Input("Token de Cider", global.CiderToken, s => { global.CiderToken = s; global.Save(); }, true);
        }
        foreach (var spec in target.Specs.Where(x => x.Group == group && x.Key is not ("backgroundimage" or "dim") && !EditorWindow.LayoutKeys.Contains(x.Key) && (target.Scene==null || group is "Audio" or "Fondo" or "Rendimiento")))
        {
            if (spec.Kind is "toggle" or "bool") Toggle(spec.Title, target.On(spec.Key), b => target.Set(spec.Key, b));
            else if (spec.Kind == "slider") { var caption = new TextBlock { Text = $"{L10n.Text(spec.Title)}: {target.N(spec.Key):0.###}" }; content.Children.Add(caption); var slider = new WheelSafeSlider { Minimum = spec.Min, Maximum = spec.Max, Value = target.N(spec.Key), TickFrequency = spec.Step, IsSnapToTickEnabled = true }; slider.PropertyChanged += (_, e) => { if (e.Property == Slider.ValueProperty) { caption.Text = $"{L10n.Text(spec.Title)}: {slider.Value:0.###}"; target.Set(spec.Key, slider.Value); } }; content.Children.Add(slider); }
            else if(spec.Kind=="color"){
                var solid=new StackPanel{Spacing=4};
                solid.Children.Add(new TextBlock{Text=L10n.Text(spec.Title)});
                solid.Children.Add(ColorDialog.Button(this,target.Text(spec.Key),s=>target.Set(spec.Key,s)));
                content.Children.Add(solid);
                content.Children.Add(GradientEditor.Create(this,()=>target.Gradient(spec.Key),g=>{target.Gradients[spec.Key]=g;target.Save();},
                    start:target.Text(spec.Key),gradientState:on=>solid.IsVisible=!on));
            }
            else Input(spec.Title, target.Text(spec.Key), s => { if (spec.Kind == "color" && !Color.TryParse(s, out _)) return; target.Set(spec.Key, s); });
        }
        if (group == "Rendimiento") { if(windowsGraphics){var pending=new TextBlock{TextWrapping=TextWrapping.Wrap};Label("Motor de visualizadores · todas las pantallas");var engine=new ComboBox{ItemTemplate=LocalizedChoices.Template,ItemsSource=RenderEngines.Choices,SelectedItem=global.WindowsEngine,HorizontalAlignment=HorizontalAlignment.Stretch};engine.SelectionChanged+=(_,_)=>{global.WindowsEngine=RenderEngines.Normalize(engine.SelectedItem?.ToString());global.Save();Update();};content.Children.Add(engine);Label("Skia mantiene todas las API de interfaz. Direct3D 11 dibuja líneas por lotes en la GPU; Direct2D usa trazados vectoriales de Windows. Los motores nativos usan DirectX 11 para compartir texturas; si no es posible, se vuelve a Skia. El rendimiento depende de tu equipo.");Label("API de interfaz · Skia");var renderer=new ComboBox{ItemTemplate=LocalizedChoices.Template,ItemsSource=GraphicsBackend.Choices,SelectedItem=global.WindowsRenderer,HorizontalAlignment=HorizontalAlignment.Stretch};var apply=new Button{Content=L10n.Text("Aplicar y reiniciar"),IsEnabled=restart!=null};void Update(){pending.Text=global.WindowsRenderer==GraphicsBackend.Requested&&global.WindowsEngine==RenderEngines.Requested?L10n.Text("El motor elegido está aplicado. Si no es compatible, se usa una alternativa."):L10n.Text("Cambio guardado. Reinicia para aplicar el nuevo motor.");}renderer.SelectionChanged+=(_,_)=>{global.WindowsRenderer=GraphicsBackend.Normalize(renderer.SelectedItem?.ToString());global.Save();Update();};apply.Click+=(_,_)=>restart?.Invoke();content.Children.Add(renderer);content.Children.Add(pending);content.Children.Add(apply);Update();Label("Vulkan y OpenGL dependen del controlador. Si no arrancan, se intenta DirectX 11 y después CPU. CPU prioriza compatibilidad. DirectX 12 no está disponible en este motor.");} Label("Perfil de rendimiento"); var profile = new ComboBox {ItemTemplate=LocalizedChoices.Template, ItemsSource = new[] { "Automático", "Calidad", "Ligero" }, SelectedItem = target.RenderProfile, HorizontalAlignment = HorizontalAlignment.Stretch }; profile.SelectionChanged += (_, _) => { target.RenderProfile = profile.SelectedItem?.ToString() ?? "Automático"; target.Save(); }; content.Children.Add(profile); content.Children.Add(performanceText); Refresh(); Label("Automático ajusta el detalle del orbe si falta margen de dibujo. Ligero limita la malla, elimina el resplandor y usa hasta 60 FPS para equipos antiguos."); Toggle("Pausar con una ventana maximizada",target.SuspendMaximized,b=>{target.SuspendMaximized=b;target.Save();}); Toggle("Pausar con una app a pantalla completa", target.SuspendFullscreen, b => { target.SuspendFullscreen = b; target.Save(); }); Toggle("Pausar animación", target.Paused, b => target.Paused = b); Label("Dibujo a la resolución nativa de cada pantalla. La sincronización de la pantalla puede limitar los FPS."); }
    }
}
