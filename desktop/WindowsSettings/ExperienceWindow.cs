using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Windowing;
using System.Diagnostics;
using System.IO.Pipes;
using System.Text;
using System.Text.Json.Nodes;
using System.Runtime.InteropServices;
using WinRT.Interop;
namespace WirePulse.WindowsSettings;
sealed class ExperienceWindow:Window {
 readonly string pipe;readonly Canvas canvas=new();readonly Image logo=new(){Width=42,Height=42};readonly TextBlock brand=new(){Text="WirePulse",FontSize=22,FontWeight=Microsoft.UI.Text.FontWeights.Bold};StackPanel body=new(){Width=548,Spacing=14};readonly ContentControl pageHost=new(){Width=548,HorizontalContentAlignment=HorizontalAlignment.Stretch};readonly Grid titleBar=new(){Height=80};readonly Border root;readonly DispatcherTimer poll=new(){Interval=TimeSpan.FromMilliseconds(350)};JsonObject state=new();bool expanded,finishing,allowClose;int borderResult,cornerResult;double scale=1;string page="setup";Windows.Graphics.PointInt32 center;
 public ExperienceWindow(string[] args){pipe=args[Array.IndexOf(args,"--pipe")+1];Title="WirePulse";SystemBackdrop=new DesktopAcrylicBackdrop();ExtendsContentIntoTitleBar=true;if(AppWindow.Presenter is OverlappedPresenter presenter){presenter.IsResizable=false;presenter.IsMaximizable=false;presenter.IsAlwaysOnTop=true;}
  AppWindow.Resize(new(620,640));var area=DisplayArea.GetFromWindowId(AppWindow.Id,DisplayAreaFallback.Primary).WorkArea;center=new(area.X+area.Width/2,area.Y+area.Height/2);AppWindow.Move(new(center.X-310,center.Y-320));
  root=new Border{BorderThickness=new Thickness(0),Background=new SolidColorBrush(Windows.UI.Color.FromArgb(75,24,28,38)),Child=canvas};root.RequestedTheme=ElementTheme.Dark;Content=root;
  canvas.Children.Add(titleBar);canvas.Children.Add(logo);canvas.Children.Add(brand);canvas.Children.Add(pageHost);ConfigureChrome(true);root.KeyDown+=(_,e)=>{if(e.Key==Windows.System.VirtualKey.Escape)Close();};Canvas.SetLeft(pageHost,36);Canvas.SetTop(pageHost,106);pageHost.Content=body;pageHost.Visibility=Visibility.Collapsed;Layout();
  poll.Tick+=async(_,_)=>{if(page!="update")return;try{state=await Request("get");status.Text=state["status"]?.GetValue<string>()??"";progress.Value=(state["progress"]?.GetValue<double>()??0)*100;foreach(var button in actions.Children.OfType<Button>())button.IsEnabled=state["installing"]?.GetValue<bool>()!=true;}catch{state["installing"]=false;Close();}};
  root.Loaded+=async(_,_)=>{try{var image=new BitmapImage();var file=await Windows.Storage.StorageFile.GetFileFromPathAsync(System.IO.Path.GetFullPath(System.IO.Path.Combine(AppContext.BaseDirectory,"..","Assets","WirePulse.png")));using(var stream=await file.OpenReadAsync()){await image.SetSourceAsync(stream);}if(image.PixelWidth==0)throw new Exception("Logo did not decode");logo.Source=image;state=await Request("get");scale=root.XamlRoot.RasterizationScale;Layout();if(args.Contains("--experience-test")){await Task.Delay(120);VerifyChrome(true);Setup();if(body.Children.OfType<CheckBox>().Count()!=6)throw new Exception("Missing native setup choices");ChooseLayout();OfferTour(false);News();Update();if(actions.Children.Count!=3)throw new Exception("Missing update actions");News();await Request("tested");SendMessage(WindowNative.GetWindowHandle(this),0x112,new IntPtr(0xf060),IntPtr.Zero);return;}if(state["update"]!=null)Update();else if(state["setup"]?.GetValue<bool>()==true)Setup();else if(state["layout"]?.GetValue<bool>()==true)ChooseLayout();else News();}catch(Exception e){if(args.Contains("--experience-test")){File.WriteAllText(Path.Combine(Path.GetTempPath(),"WirePulse-settings-error.txt"),e.ToString());allowClose=true;Close();return;}pageHost.Visibility=Visibility.Visible;pageHost.Content=body;body.Children.Add(Text(e.Message));}};
  Closed+=(_,_)=>poll.Stop();AppWindow.Closing+=(_,e)=>{if(state["installing"]?.GetValue<bool>()==true){e.Cancel=true;return;}if(!allowClose&&expanded&&page!="update"){e.Cancel=true;DispatcherQueue.TryEnqueue(async()=>await Finish(page=="news"));}};
 }
 // Let DWM clip the whole acrylic surface; a rounded XAML border leaves square backdrop corners.
 [DllImport("user32.dll")]static extern IntPtr SendMessage(IntPtr window,uint message,IntPtr wParam,IntPtr lParam);
 [DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr window,int attribute,ref uint value,int size);
 void ConfigureChrome(bool showCaption){
  if(AppWindow.Presenter is OverlappedPresenter presenter&&presenter.HasTitleBar!=showCaption)presenter.SetBorderAndTitleBar(showCaption,showCaption);
  ExtendsContentIntoTitleBar=true;SetTitleBar(showCaption?titleBar:null);
  var transparent=Windows.UI.Color.FromArgb(0,0,0,0);var white=Windows.UI.Color.FromArgb(255,255,255,255);
  AppWindow.TitleBar.ButtonBackgroundColor=transparent;AppWindow.TitleBar.ButtonInactiveBackgroundColor=transparent;
  AppWindow.TitleBar.ButtonForegroundColor=white;AppWindow.TitleBar.ButtonInactiveForegroundColor=Windows.UI.Color.FromArgb(255,170,170,170);
  // Other caption states, including the red close hover, are drawn by Windows.
  var handle=WindowNative.GetWindowHandle(this);uint noBorder=0xfffffffe,round=2,dark=1;
  DwmSetWindowAttribute(handle,20,ref dark,4);cornerResult=DwmSetWindowAttribute(handle,33,ref round,4);borderResult=DwmSetWindowAttribute(handle,34,ref noBorder,4);
 }
 void VerifyChrome(bool showCaption){
  if(AppWindow.Presenter is not OverlappedPresenter presenter||presenter.HasTitleBar!=showCaption||!presenter.IsAlwaysOnTop)throw new Exception("Incorrect native caption visibility");
  if(!root.BorderThickness.Equals(new Thickness(0))||!root.CornerRadius.Equals(new CornerRadius(0)))throw new Exception("Unexpected XAML outline or backdrop corners");
  var position=AppWindow.Position;int x=position.X+AppWindow.Size.Width-(int)(23*scale),y=position.Y+(int)(16*scale);
  var hit=SendMessage(WindowNative.GetWindowHandle(this),0x84,IntPtr.Zero,new IntPtr((y<<16)|(x&0xffff))).ToInt32();
  if((hit==20)!=showCaption)throw new Exception("Close hit target is not the native Windows caption");
  if(OperatingSystem.IsWindowsVersionAtLeast(10,0,22000)){
   // Border color and corner preference are set-only DWM attributes.
   if(borderResult!=0||cornerResult!=0)throw new Exception($"DWM frame styling failed: border={borderResult:X8}, corners={cornerResult:X8}");
  }
 }
 async Task<JsonObject> Request(string op,JsonObject? data=null){data??=new();data["op"]=op;using var socket=new NamedPipeClientStream(".",pipe,PipeDirection.InOut,PipeOptions.Asynchronous);using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(10));await socket.ConnectAsync(timeout.Token);using var reader=new StreamReader(socket,Encoding.UTF8,leaveOpen:true);using var writer=new StreamWriter(socket,new UTF8Encoding(false),leaveOpen:true){AutoFlush=true};await writer.WriteLineAsync(data.ToJsonString());var reply=JsonNode.Parse(await reader.ReadLineAsync(timeout.Token)??"{}")!.AsObject();if(reply["error"]!=null)throw new Exception(reply["error"]!.GetValue<string>());return reply;}
 static TextBlock Text(string value,double size=15)=>new(){Text=L10n.Text(value),FontSize=size,TextWrapping=TextWrapping.Wrap,Foreground=new SolidColorBrush(Windows.UI.Color.FromArgb(255,240,242,248))};
 Button Button(string title,Func<Task> action){var b=new Button{Content=L10n.Text(title)};b.Click+=async(_,_)=>{b.IsEnabled=false;try{await action();}catch(Exception e){body.Children.Add(Text(e.Message));}finally{b.IsEnabled=true;}};return b;}
 CheckBox Check(string title,bool value){var c=new CheckBox{Content=L10n.Text(title),IsChecked=value};body.Children.Add(c);return c;}
 void BeginPage(string next){
  page=next;body=new StackPanel{Width=548,Spacing=14};
 }
 void Expand(){ConfigureChrome(true);
  if(expanded)pageHost.ContentTransitions=new TransitionCollection{new EntranceThemeTransition{FromHorizontalOffset=0,FromVerticalOffset=28}};
  pageHost.Content=body;pageHost.Visibility=Visibility.Visible;expanded=true;Layout();if(page!="update")_=Request("expanded",new(){["news"]=page=="news"});}
 void Layout(){const int w=620,h=640;AppWindow.MoveAndResize(new(center.X-(int)(w*scale)/2,center.Y-(int)(h*scale)/2,(int)(w*scale),(int)(h*scale)));logo.Width=logo.Height=42;Canvas.SetLeft(logo,28);Canvas.SetTop(logo,24);brand.FontSize=22;Canvas.SetLeft(brand,84);Canvas.SetTop(brand,31);titleBar.Width=w;}
 async Task Finish(bool acknowledge=false){if(finishing)return;finishing=true;body.IsHitTestVisible=false;try{if(acknowledge)await Request("ack");await Request("finish");for(int i=0;i<30;i++){await Task.Delay(100);var result=await Request("get");if(result["finished"]?.GetValue<bool>()==true)break;}}catch(Exception e){File.WriteAllText(Path.Combine(Path.GetTempPath(),"WirePulse-settings-error.txt"),e.ToString());}finally{allowClose=true;Close();}}
 void Setup(){BeginPage("setup");body.Children.Add(Text("Vamos a preparar tu escritorio",24));var startup=Check("Abrir WirePulse al iniciar sesión",state["startup"]?.GetValue<bool>()==true);var priority=Check("Inicio prioritario (Windows)",state["priority"]?.GetValue<bool>()==true);var automatic=Check("Comprobar actualizaciones automáticamente",state["automatic"]?.GetValue<bool>()==true);var splash=Check("Mostrar la splash en cada inicio",state["splash"]?.GetValue<bool>()==true);var fullscreen=Check("Pausar con una app a pantalla completa",state["pauseFullscreen"]?.GetValue<bool>()??true);var maximized=Check("Pausar con una ventana maximizada",state["pauseMaximized"]?.GetValue<bool>()??true);var channel=new ComboBox{ItemsSource=new[]{L10n.Text("Estable"),L10n.Text("Beta (prereleases)")},SelectedIndex=state["channel"]?.GetValue<string>()=="beta"?1:0};body.Children.Add(channel);body.Children.Add(Button("Continuar",async()=>{state=await Request("save",new(){["startup"]=startup.IsChecked==true,["priority"]=priority.IsChecked==true,["automatic"]=automatic.IsChecked==true,["splash"]=splash.IsChecked==true,["pauseFullscreen"]=fullscreen.IsChecked==true,["pauseMaximized"]=maximized.IsChecked==true,["channel"]=channel.SelectedIndex==1?"beta":"stable"});if(state["news"]?.GetValue<bool>()==true)News();else if(state["layout"]?.GetValue<bool>()==true)ChooseLayout();else{await Finish();}}));body.Children.Add(SetupMusicButton());Expand();}
 Button SetupMusicButton(){
  string Label()=>state["muted"]?.GetValue<bool>()==true?"Activar canción de inicio":"Silenciar canción de inicio";
  Button? button=null;
  button=Button(Label(),async()=>{state=await Request("mute");button!.Content=L10n.Text(Label());});
  return button;
 }
 void ChooseLayout(){
  BeginPage("layout");
  var title=Text("¿Cómo empezamos?",30);title.FontWeight=Microsoft.UI.Text.FontWeights.SemiBold;
  body.Children.Add(title);
  var choices=new Grid{ColumnSpacing=16};
  for(int i=0;i<2;i++)choices.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});
  foreach(bool clean in new[]{false,true}){
   string name=clean?"Limpio":"Por defecto";
   var photo=new Image{Height=132,Stretch=Stretch.Uniform};
   var path=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"..","Assets",clean?"onboarding-clean.png":"onboarding-default.png"));
   if(File.Exists(path))photo.Source=new BitmapImage(new Uri(path));
   var heading=Text(name,19);heading.FontWeight=Microsoft.UI.Text.FontWeights.SemiBold;
   var detail=Text(clean?"Tu fondo, dos espectros y espacio para añadir lo que quieras.":"La plantilla de WirePulse. Puedes cambiarla más adelante.",14);
   var tile=Button(name,()=>{OfferTour(clean);return Task.CompletedTask;});
   tile.HorizontalAlignment=HorizontalAlignment.Stretch;tile.HorizontalContentAlignment=HorizontalAlignment.Stretch;tile.Padding=new Thickness(10);
   Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(tile,L10n.Text(name));
   tile.Content=new StackPanel{Spacing=8,Children={photo,heading,detail}};
   Grid.SetColumn(tile,clean?1:0);choices.Children.Add(tile);
  }
  body.Children.Add(choices);body.Children.Add(SetupMusicButton());Expand();
 }
 void OfferTour(bool clean){
  BeginPage("tour");
  var title=Text("¿Quieres aprender a usar WirePulse?",30);title.TextAlignment=TextAlignment.Center;
  title.FontWeight=Microsoft.UI.Text.FontWeights.SemiBold;body.Children.Add(title);
  var emoji=Text("🤔",96);emoji.TextAlignment=TextAlignment.Center;body.Children.Add(emoji);
  async Task FinishChoice(bool tour){
   await Request("layout-finish",new(){["clean"]=clean,["tour"]=tour});
   await Finish();
  }
  var start=Button("Sí, hazme un tour",()=>FinishChoice(true));
  start.Background=new SolidColorBrush(Windows.UI.Color.FromArgb(255,0,105,215));
  var actions=new StackPanel{Orientation=Orientation.Horizontal,Spacing=10,HorizontalAlignment=HorizontalAlignment.Center,
   Children={start,Button("Nah, ya lo descubro yo",()=>FinishChoice(false))}};
  body.Children.Add(actions);
  body.Children.Add(new StackPanel{Orientation=Orientation.Horizontal,Spacing=10,Children={SetupMusicButton(),Button("Atrás",()=>{ChooseLayout();return Task.CompletedTask;})}});
  Expand();
 }
 void News(){BeginPage("news");var title=Text("Novedades de\nWirePulse",32);title.FontWeight=Microsoft.UI.Text.FontWeights.Bold;title.TextAlignment=TextAlignment.Center;body.Children.Add(title);body.Children.Add(Text(state["version"]?.GetValue<string>()??"",13));var current=new StackPanel{Spacing=20};
  var history=new StackPanel{Spacing=20};
  string? last=null;
  foreach(var note in state["notes"]?.AsArray()??[]){
   var next=note?["historyVersion"]?.GetValue<string>();
   var rows=next is null?current:history;
   if(next!=null && next!=last){
    last=next;
    var version=Text(next,13);version.FontWeight=Microsoft.UI.Text.FontWeights.SemiBold;rows.Children.Add(version);
   }
   var heading=Text(note?["title"]?.GetValue<string>()??"",19);heading.FontWeight=Microsoft.UI.Text.FontWeights.SemiBold;var copy=new StackPanel{Spacing=5,Children={heading,Text(note?["description"]?.GetValue<string>()??"")}};var row=new Grid();row.ColumnDefinitions.Add(new(){Width=new GridLength(48)});row.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});row.Children.Add(new FontIcon{Glyph=note?["icon"]?.GetValue<string>() switch{"music"=>"\uE8D6","update"=>"\uE72C",_=>"\uE734"},FontSize=28,Foreground=new SolidColorBrush(Windows.UI.Color.FromArgb(255,255,45,85)),VerticalAlignment=VerticalAlignment.Top});Grid.SetColumn(copy,1);row.Children.Add(copy);rows.Children.Add(row);
  }
  if(history.Children.Count>0)current.Children.Add(new Expander{Header=L10n.Text("Cambios de versiones anteriores"),HorizontalAlignment=HorizontalAlignment.Stretch,HorizontalContentAlignment=HorizontalAlignment.Stretch,Content=history});
  body.Children.Add(new ScrollViewer{Content=current,MaxHeight=320});string MusicLabel()=>state["newsMuted"]?.GetValue<bool>()==true?"Activar canción de What's New":"Silenciar canción de What's New";Button? mute=null;mute=Button(MusicLabel(),async()=>{mute!.IsEnabled=false;try{state=await Request("mute-news");mute.Content=L10n.Text(MusicLabel());}finally{mute.IsEnabled=true;}});var finish=Button("Continuar",async()=>{if(state["layout"]?.GetValue<bool>()==true){state=await Request("ack");ChooseLayout();}else await Finish(true);});body.Children.Add(new StackPanel{Orientation=Orientation.Horizontal,Spacing=12,Children={mute,finish}});Expand();}
 readonly TextBlock status=Text("Se descargará desde GitHub y se verificará antes de instalar.");readonly ProgressBar progress=new(){Minimum=0,Maximum=100};readonly StackPanel actions=new(){Spacing=12};
 void Update(){BeginPage("update");body.Children.Add(Text("Hay una nueva versión de WirePulse.",24));body.Children.Add(Text((state["version"]?.GetValue<string>()??"")+" → "+(state["update"]?.GetValue<string>()??"")));body.Children.Add(status);body.Children.Add(progress);actions.Children.Add(Button("Actualizar",async()=>{state=await Request("install");}));actions.Children.Add(Button("Omitir esta versión",async()=>{await Request("skip");Close();}));actions.Children.Add(Button("No me vuelvas a preguntar",async()=>{await Request("never");Close();}));body.Children.Add(actions);Expand();poll.Start();}
}
