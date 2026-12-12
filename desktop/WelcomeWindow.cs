using Avalonia;
using Avalonia.Controls;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Styling;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using System.Diagnostics;
using System.Text.Json;
namespace WirePulse;

public sealed class WelcomeState(string? path = null)
{
 readonly string file = path ?? Path.Combine(Settings.Folder, "welcome.json");
 sealed record Preferences(string CompletedVersion="",bool ShowOnStartup=false,string SeenNewsVersion="",bool NewsMusicMuted=false,bool SetupMusicMuted=false);
 Preferences Read(){try{return JsonSerializer.Deserialize<Preferences>(File.ReadAllText(file),new JsonSerializerOptions{PropertyNameCaseInsensitive=true})??new();}catch{return new();}}
 void Write(Preferences value){Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);var temp=file+".tmp";File.WriteAllText(temp,JsonSerializer.Serialize(value,new JsonSerializerOptions{PropertyNamingPolicy=JsonNamingPolicy.CamelCase}));File.Move(temp,file,true);}
 public bool Needs(string version)=>Read().CompletedVersion!=version;
 public bool NeedsSetup(bool startupAsked=false)=>string.IsNullOrEmpty(Read().CompletedVersion)&&!startupAsked;
 public bool NeedsNews(string version)=>Read().SeenNewsVersion!=version;
 public void CompleteNews(string version)=>Write(Read() with{SeenNewsVersion=version});
 public bool ShowOnStartup{get=>Read().ShowOnStartup;set=>Write(Read() with{ShowOnStartup=value});}
 public bool SetupMusicMuted{get=>Read().SetupMusicMuted;set=>Write(Read() with{SetupMusicMuted=value});}
 public bool NewsMusicMuted{get=>Read().NewsMusicMuted;set=>Write(Read() with{NewsMusicMuted=value});}
 public void Complete(string version)=>Write(Read() with{CompletedVersion=version});
}

public enum WelcomePhase{Intro,Setup,News,Layout,Tour}
public sealed class WelcomeWindow : Window
{
 public const double SetupWidth=620,SetupHeight=640;
 readonly Canvas canvas=new(){ClipToBounds=true};readonly Image logo;readonly TextBlock name;readonly StackPanel form;readonly TextBlock error=new(){Foreground=Brushes.OrangeRed,TextWrapping=TextWrapping.Wrap};
 readonly SetupMusic music=new();readonly WelcomeState preferences;
 readonly bool startWithLayout;
 readonly Action<bool,bool>? onLayoutChoice;
 readonly Dictionary<bool,Bitmap> layoutPreviews=[];
 (bool Clean,bool Tour)? choice;readonly Bitmap bitmap;readonly bool initialSetup,showNews,audioEnabled;readonly Action<bool>? saveSplash;readonly Action? acknowledgeNews;readonly Func<bool,bool,bool,string,bool,bool,string?> save;
 readonly Button close=new(){Content="×",Width=32,Height=32,IsVisible=false};readonly Image backdrop=new(){Width=SetupWidth,Height=SetupHeight,Opacity=.75,IsHitTestVisible=false};Bitmap? backdropBitmap;
 bool configured,finishing,allowClose;
 bool hasShownPage;
 CancellationTokenSource? pageEntrance;
 readonly CheckBox startup,high,updates,splashToggle,fullscreenToggle,maximizedToggle;readonly ComboBox channels;
 public static double IntroDuration{get;}=ReadDuration();
 static double ReadDuration(){try{using var reader=new BinaryReader(File.OpenRead(Path.Combine(AppContext.BaseDirectory,"Assets","Welcome.wav")));reader.ReadBytes(12);int bytesPerSecond=176400;while(reader.BaseStream.Position+8<=reader.BaseStream.Length){string id=System.Text.Encoding.ASCII.GetString(reader.ReadBytes(4));int size=reader.ReadInt32();long next=reader.BaseStream.Position+size+(size&1);if(id=="fmt "){reader.ReadBytes(8);bytesPerSecond=reader.ReadInt32();}if(id=="data")return(double)size/Math.Max(1,bytesPerSecond);reader.BaseStream.Position=next;}}catch{}return 6.136;}
 public WelcomeWindow(bool enabled,bool priority,bool automatic,string channel,Func<bool,bool,bool,string,bool,bool,string?> save,bool playSound=true,bool initialSetup=true,bool showOnStartup=false,Action<bool>? saveSplash=null,bool showNews=false,Action? acknowledgeNews=null,bool skipIntro=false,bool pauseFullscreen=true,bool pauseMaximized=true,WelcomeState? preferences=null,bool startWithLayout=false,Action<bool,bool>? onLayoutChoice=null)
 {
  this.preferences=preferences??new();
  this.startWithLayout=startWithLayout;this.onLayoutChoice=onLayoutChoice;
  this.initialSetup=initialSetup;this.showNews=showNews;this.saveSplash=saveSplash;this.acknowledgeNews=acknowledgeNews;this.save=save;audioEnabled=playSound;
  Topmost=true;Title="WirePulse";Width=SetupWidth;Height=SetupHeight;CanResize=false;WindowDecorations=WindowDecorations.Full;WindowStartupLocation=WindowStartupLocation.CenterScreen;
  TransparencyLevelHint=[WindowTransparencyLevel.AcrylicBlur,WindowTransparencyLevel.Blur,WindowTransparencyLevel.Transparent];TransparencyBackgroundFallback=new SolidColorBrush(Color.Parse("#242730"));Background=Brushes.Transparent;
  Icon=new WindowIcon(Path.Combine(AppContext.BaseDirectory,"Assets","WirePulse.png"));bitmap=new Bitmap(Path.Combine(AppContext.BaseDirectory,"Assets","WirePulse.png"));
  canvas.Children.Add(backdrop);logo=new Image{Source=bitmap,Width=42,Height=42};name=new TextBlock{Text="WirePulse",FontSize=22,FontWeight=FontWeight.Bold,Foreground=Brushes.White,Width=190,FontFamily=new FontFamily("Inter"),TextAlignment=TextAlignment.Left};canvas.Children.Add(logo);canvas.Children.Add(name);
  startup=new CheckBox{Content=L10n.Text("Abrir WirePulse al iniciar sesión"),IsChecked=enabled};high=new CheckBox{Content=L10n.Text("Inicio prioritario (Windows)"),IsChecked=priority,IsVisible=OperatingSystem.IsWindows(),IsEnabled=enabled};startup.IsCheckedChanged+=(_,_)=>high.IsEnabled=startup.IsChecked==true;
  updates=new CheckBox{Content=L10n.Text("Comprobar actualizaciones automáticamente"),IsChecked=automatic};splashToggle=new CheckBox{Content=L10n.Text("Mostrar la splash en cada inicio"),IsChecked=showOnStartup};channels=new ComboBox{ItemsSource=new[]{L10n.Text("Estable"),L10n.Text("Beta (prereleases)")},SelectedIndex=channel=="beta"?1:0,HorizontalAlignment=Avalonia.Layout.HorizontalAlignment.Stretch};
  fullscreenToggle=new CheckBox{Content=L10n.Text("Pausar con una app a pantalla completa"),IsChecked=pauseFullscreen};
  maximizedToggle=new CheckBox{Content=L10n.Text("Pausar con una ventana maximizada"),IsChecked=pauseMaximized};
  form=new StackPanel{Spacing=12,Width=548,Opacity=0,IsVisible=false};canvas.Children.Add(form);canvas.Children.Add(close);Canvas.SetLeft(form,36);Canvas.SetTop(form,106);
  close.Click+=(_,_)=>Close();KeyDown+=(_,e)=>{if(e.Key==Avalonia.Input.Key.Escape)Close();};canvas.PointerPressed+=(_,e)=>{if(e.Source==canvas&&e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)BeginMoveDrag(e);};
  Closing+=(_,e)=>{if(!allowClose&&Phase!=WelcomePhase.Intro){e.Cancel=true;if(!finishing&&Phase==WelcomePhase.News){acknowledgeNews?.Invoke();NewsAcknowledged=true;configured=true;}Dispatcher.UIThread.Post(async()=>await Finish());}};
  Content=new Border{CornerRadius=new CornerRadius(28),BorderThickness=new Thickness(1),BorderBrush=new SolidColorBrush(Color.Parse("#50ffffff")),Background=new SolidColorBrush(Color.Parse("#55202630")),ClipToBounds=true,Child=canvas};
  var screen=Screens.Primary??Screens.All.FirstOrDefault();if(screen!=null&&OperatingSystem.IsLinux()){backdropBitmap=WelcomeBackdrop.Capture(screen,SetupWidth,SetupHeight);backdrop.Source=backdropBitmap;}
  Opened+=(_,_)=>{PositionHeader();ShowSetup(false);};Closed+=(_,_)=>{pageEntrance?.Cancel();music.Dispose();bitmap.Dispose();backdropBitmap?.Dispose();foreach(var preview in layoutPreviews.Values)preview.Dispose();if(choice is {} picked)onLayoutChoice?.Invoke(picked.Clean,picked.Tour);};
 }
 public WelcomePhase Phase{get;private set;}=WelcomePhase.Intro;
 public bool Configured=>configured;
 public bool NewsAcknowledged{get;private set;}
 Button MusicButton(bool news=false){
  music.Muted=news?preferences.NewsMusicMuted:preferences.SetupMusicMuted;
  string Label()=>L10n.Text(news
   ? (music.Muted?"Activar canción de What's New":"Silenciar canción de What's New")
   : (music.Muted?"Activar canción de inicio":"Silenciar canción de inicio"));
  var mute=new Button{Content=Label()};
  mute.Click+=(_,_)=>{
   bool next=!music.Muted;
   try{if(news)preferences.NewsMusicMuted=next;else preferences.SetupMusicMuted=next;music.Muted=next;mute.Content=Label();}
   catch(Exception failure){error.Text=failure.Message;}
  };
  return mute;
 }
 void BuildSetup(){form.Children.Clear();form.Spacing=12;form.Children.Add(new TextBlock{Text=L10n.Text("Vamos a preparar tu escritorio"),FontSize=23,FontWeight=FontWeight.SemiBold});foreach(var control in new Control[]{startup,high,updates,splashToggle,fullscreenToggle,maximizedToggle,new TextBlock{Text=L10n.Text("Canal de actualizaciones")},channels,new TextBlock{Text=L10n.Text("Puedes cambiar estas opciones más adelante en Ajustes."),TextWrapping=TextWrapping.Wrap,Foreground=Brushes.LightGray},error})form.Children.Add(control);
  var finish=new Button{Content=L10n.Text(showNews?"Continuar":"Empezar")};finish.Click+=async(_,_)=>{try{var message=save(startup.IsChecked==true,startup.IsChecked==true&&high.IsChecked==true,updates.IsChecked==true,channels.SelectedIndex==1?"beta":"stable",fullscreenToggle.IsChecked==true,maximizedToggle.IsChecked==true);if(message!=null){error.Text=L10n.Text(message);return;}saveSplash?.Invoke(splashToggle.IsChecked==true);configured=true;if(showNews)ShowNews();else if(onLayoutChoice!=null)ChooseLayout();else await Finish();}catch(Exception e){error.Text=L10n.Text("No se pudieron guardar los ajustes iniciales: ")+e.Message;}};form.Children.Add(new StackPanel{Orientation=Avalonia.Layout.Orientation.Horizontal,Spacing=12,HorizontalAlignment=Avalonia.Layout.HorizontalAlignment.Right,Children={MusicButton(),finish}});
 }
 void BuildNews(){form.Children.Clear();form.Spacing=18;error.Text="";form.Children.Add(new TextBlock{Text=L10n.Text("Novedades de\nWirePulse"),FontSize=32,FontWeight=FontWeight.Bold,TextAlignment=TextAlignment.Center,HorizontalAlignment=Avalonia.Layout.HorizontalAlignment.Stretch,Foreground=Brushes.White});form.Children.Add(new TextBlock{Text=UpdateService.InstalledVersion,FontSize=13,Foreground=new SolidColorBrush(Color.Parse("#ff5b80")),HorizontalAlignment=Avalonia.Layout.HorizontalAlignment.Center});
  var current=new StackPanel{Spacing=20};
  var history=new StackPanel{Spacing=20};
  string? last=null;
  foreach(var feature in WhatsNewContent.Entries){
   var next=feature.HistoryVersion;
   var rows=next is null?current:history;
   if(next!=null && next!=last){
    last=next;
    rows.Children.Add(new TextBlock{Text=next,FontSize=13,FontWeight=FontWeight.SemiBold});
   }
   string path=feature.Icon switch{"music"=>"M9,18 L9,5 L20,3 L20,16 M9,8 L20,6 M9,18 C9,22 2,23 2,19 C2,15 9,15 9,18 M20,16 C20,20 13,21 13,17 C13,13 20,13 20,16", "update"=>"M20,8 A9,9 0 1,0 21,15 M20,2 L20,8 L14,8 M8,12 L11,15 L17,9",_=>"M12,1 L15,9 L23,12 L15,15 L12,23 L9,15 L1,12 L9,9 Z"};var icon=new Avalonia.Controls.Shapes.Path{Data=StreamGeometry.Parse(path),Width=32,Height=32,Stretch=Stretch.Uniform,StrokeThickness=1.8,Fill=Brushes.Transparent,Stroke=new SolidColorBrush(Color.Parse("#ff2d55")),VerticalAlignment=Avalonia.Layout.VerticalAlignment.Top,Margin=new Thickness(0,6,0,0)};var row=new Grid{ColumnDefinitions=new ColumnDefinitions("48,*")};row.Children.Add(icon);var copy=new StackPanel{Spacing=5,Children={new TextBlock{Text=L10n.Text(feature.Title),FontSize=18,FontWeight=FontWeight.SemiBold,TextWrapping=TextWrapping.Wrap},new TextBlock{Text=L10n.Text(feature.Description),FontSize=14,TextWrapping=TextWrapping.Wrap,Foreground=new SolidColorBrush(Color.Parse("#c5c7cf"))}}};Grid.SetColumn(copy,1);row.Children.Add(copy);rows.Children.Add(row);
  }
  if(history.Children.Count>0)current.Children.Add(new Expander{Header=L10n.Text("Cambios de versiones anteriores"),HorizontalAlignment=Avalonia.Layout.HorizontalAlignment.Stretch,HorizontalContentAlignment=Avalonia.Layout.HorizontalAlignment.Stretch,Content=history});
  form.Children.Add(new ScrollViewer{MaxHeight=320,Content=current});form.Children.Add(error);
  var finish=new Button{Content=L10n.Text("Continuar"),Background=new SolidColorBrush(Color.Parse("#df2558")),Foreground=Brushes.White};finish.Click+=async(_,_)=>{try{acknowledgeNews?.Invoke();NewsAcknowledged=true;configured=true;if(initialSetup&&onLayoutChoice!=null)ChooseLayout();else await Finish();}catch(Exception e){error.Text=L10n.Text("No se pudieron guardar las novedades vistas: ")+e.Message;}};form.Children.Add(new StackPanel{Orientation=Avalonia.Layout.Orientation.Horizontal,HorizontalAlignment=Avalonia.Layout.HorizontalAlignment.Right,Spacing=12,Children={MusicButton(news:true),finish}});
 }
 TextBlock GuideText(string title,double size=15)=>new(){Text=L10n.Text(title),FontSize=size,TextWrapping=TextWrapping.Wrap};
 Button GuideButton(string title,Action action){var button=new Button{Content=L10n.Text(title)};button.Click+=(_,_)=>action();return button;}
 void ChooseLayout(){
  Phase=WelcomePhase.Layout;form.Children.Clear();form.Spacing=18;
  form.Children.Add(GuideText("¿Cómo empezamos?",30));
  var choices=new Grid{ColumnDefinitions=new ColumnDefinitions("*,*"),ColumnSpacing=16};
  foreach(bool clean in new[]{false,true}){
   string name=clean?"Limpio":"Por defecto";
   string asset=Path.Combine(AppContext.BaseDirectory,"Assets",clean?"onboarding-clean.png":"onboarding-default.png");
   if(!layoutPreviews.ContainsKey(clean)&&File.Exists(asset))layoutPreviews.Add(clean,new Bitmap(asset));
   var tile=GuideButton(name,()=>OfferTour(clean));
   Avalonia.Automation.AutomationProperties.SetName(tile,L10n.Text(name));
   tile.HorizontalAlignment=Avalonia.Layout.HorizontalAlignment.Stretch;
   tile.Content=new StackPanel{Spacing=8,Children={
    new Image{Source=layoutPreviews.GetValueOrDefault(clean),Height=130,Stretch=Stretch.Uniform},
    GuideText(name,19),
    GuideText(clean?"Tu fondo, dos espectros y espacio para añadir lo que quieras.":"La plantilla de WirePulse. Puedes cambiarla más adelante.")
   }};
   Grid.SetColumn(tile,clean?1:0);choices.Children.Add(tile);
  }
  form.Children.Add(choices);form.Children.Add(MusicButton());Expand(false);
 }
 void OfferTour(bool clean){
  Phase=WelcomePhase.Tour;form.Children.Clear();
  var title=GuideText("¿Quieres aprender a usar WirePulse?",30);title.TextAlignment=TextAlignment.Center;
  var emoji=GuideText("🤔",92);emoji.TextAlignment=TextAlignment.Center;
  void FinishChoice(bool tour){choice=(clean,tour);configured=true;_=Finish();}
  form.Children.Add(title);form.Children.Add(emoji);
  form.Children.Add(new StackPanel{Orientation=Avalonia.Layout.Orientation.Horizontal,Spacing=10,HorizontalAlignment=Avalonia.Layout.HorizontalAlignment.Center,Children={
   GuideButton("Sí, hazme un tour",()=>FinishChoice(true)),GuideButton("Nah, ya lo descubro yo",()=>FinishChoice(false))
  }});
  form.Children.Add(new StackPanel{Orientation=Avalonia.Layout.Orientation.Horizontal,Spacing=10,Children={MusicButton(),GuideButton("Atrás",ChooseLayout)}});
  Expand(false);
 }
 async Task Finish(){if(finishing)return;finishing=true;form.IsEnabled=false;music.Dispose();if(audioEnabled){using var effect=new WelcomeSound();effect.Play("Shutdown.wav");await Task.Delay(600);}allowClose=true;Close();}
 void Expand(bool animate){
  if(audioEnabled)music.Start();
  form.IsVisible=true;form.Opacity=1;close.IsVisible=true;PositionHeader();
  if(hasShownPage && audioEnabled)AnimatePageEntrance();
  hasShownPage=true;
 }
 async void AnimatePageEntrance(){
  pageEntrance?.Cancel();
  using var entrance=new CancellationTokenSource();
  pageEntrance=entrance;
  form.RenderTransform=new TranslateTransform();
  var animation=new Animation{
   Duration=TimeSpan.FromMilliseconds(250),Easing=new CubicEaseOut(),
   Children={
    new KeyFrame{Cue=new Cue(0),Setters={new Setter(OpacityProperty,0d),new Setter(TranslateTransform.YProperty,28d)}},
    new KeyFrame{Cue=new Cue(1),Setters={new Setter(OpacityProperty,1d),new Setter(TranslateTransform.YProperty,0d)}}
   }
  };
  try{await animation.RunAsync(form,entrance.Token);}
  catch(OperationCanceledException){}
  finally{if(ReferenceEquals(pageEntrance,entrance))pageEntrance=null;}
 }
 public void ShowSetup(bool animate=true){if(Phase!=WelcomePhase.Intro)return;if(startWithLayout)ChooseLayout();else if(initialSetup){Phase=WelcomePhase.Setup;BuildSetup();Expand(animate);}else if(showNews)ShowNews(animate);else Close();}
 public void ShowNews(bool animate=true){if(Phase==WelcomePhase.News)return;Phase=WelcomePhase.News;BuildNews();Expand(animate);}
 void PositionHeader(){Canvas.SetLeft(logo,28);Canvas.SetTop(logo,24);Canvas.SetLeft(name,84);Canvas.SetTop(name,31);Canvas.SetLeft(close,SetupWidth-48);Canvas.SetTop(close,24);Canvas.SetLeft(backdrop,0);Canvas.SetTop(backdrop,0);}
}

sealed class WelcomeSound : IDisposable
{
#if WINDOWS
 NAudio.Wave.WaveOutEvent? output; NAudio.Wave.WaveFileReader? source;
#else
 Process? player;
#endif
 public bool IsPlaying{get{try{
#if WINDOWS
  return output?.PlaybackState==NAudio.Wave.PlaybackState.Playing;
#else
  return player is {HasExited:false};
#endif
 }catch{return false;}}}
 public void Play(string asset="Welcome.wav"){try{
  string file=Path.Combine(AppContext.BaseDirectory,"Assets",asset);
#if WINDOWS
  source=new(file);output=new();output.Init(source);output.Play();
#else
  player=new Process{StartInfo=new ProcessStartInfo("paplay"){UseShellExecute=false,RedirectStandardError=true}};player.StartInfo.ArgumentList.Add(file);player.Start();_=player.StandardError.ReadToEndAsync();
#endif
 }catch(Exception e){Trace.WriteLine("Welcome audio: "+e.Message);Dispose();}}
 public void Dispose(){
#if WINDOWS
  try{output?.Stop();}catch(Exception e){Trace.WriteLine(e);}finally{output?.Dispose();output=null;source?.Dispose();source=null;}
#else
  try{if(player is {HasExited:false})player.Kill();}catch(InvalidOperationException){}player?.Dispose();player=null;
#endif
 }
}
