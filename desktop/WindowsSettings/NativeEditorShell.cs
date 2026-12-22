using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using System.Diagnostics;
using System.Globalization;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json.Nodes;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage.Pickers;
using Windows.UI;
using WinRT.Interop;
using IOPath=System.IO.Path;
namespace WirePulse.WindowsSettings;

// WinUI owns the visible editor controls; the rendering process owns the draft and history.
sealed partial class NativeEditorShell {
 readonly Window panel=new(),toolbar=new();readonly Grid panelRoot=new();readonly StackPanel properties=new(){Spacing=14};readonly Grid orderActions=new(){ColumnSpacing=8};
 readonly ListView layers=new(){SelectionMode=ListViewSelectionMode.Single,CanReorderItems=true,CanDragItems=true,AllowDrop=true,MaxHeight=242};
 readonly StackPanel tutorial=new(){Spacing=7};readonly TextBlock tutorialHint=Label(""),tutorialTitle=Label(""),tutorialReport=Label("Si algo no va como debería, usa «Reportar un error en GitHub» en la barra lateral de Ajustes. Se agradece mucho la información que puedas aportar.",true);readonly Image tutorialImage=new(){Height=85,Stretch=Stretch.Uniform};readonly Button tutorialProperties=new(),tutorialNext=new();AppBarButton? tutorialAdd,tutorialSave;ComboBox? orbModePicker;int tutorialStep,liveTutorialStep;bool tutorialDismissed,tutorialReadyToSave;
 readonly InfoBar error=new(){IsOpen=false,IsClosable=true};readonly CommandBar commands=new(){HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,IsDynamicOverflowEnabled=true,DefaultLabelPosition=CommandBarDefaultLabelPosition.Right};
 readonly DispatcherTimer poll=new(){Interval=TimeSpan.FromMilliseconds(150)},flush=new(){Interval=TimeSpan.FromMilliseconds(60)};
 readonly SemaphoreSlim transport=new(1);readonly Dictionary<string,JsonObject> pending=[];readonly string pipe;readonly string[] args;
 JsonObject state=new();Task writes=Task.CompletedTask;bool updating,closing,busy,confirming;string selected="",layerKey="";int revision=-1,hostProcess;AppBarButton? undoButton,redoButton;AppBarToggleButton? snapButton;
 [DllImport("user32.dll",EntryPoint="SetWindowLongPtrW",SetLastError=true)]static extern IntPtr SetWindowLongPtr(IntPtr hwnd,int index,IntPtr value);
 [DllImport("user32.dll")]static extern bool SetWindowPos(IntPtr window,IntPtr after,int x,int y,int width,int height,uint flags);
 [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr hwnd);
 [DllImport("user32.dll")]static extern bool ReleaseCapture();
 [DllImport("user32.dll",EntryPoint="GetWindowLongPtrW",SetLastError=true)]static extern IntPtr GetWindowLongPtr(IntPtr hwnd,int index);
 [DllImport("user32.dll")]static extern IntPtr SendMessage(IntPtr hwnd,uint message,IntPtr w,IntPtr l);
 static void HideWindowBorder(Window window)
 {
  var handle = WindowNative.GetWindowHandle(window);
  const int styleIndex = -16, extendedStyleIndex = -20;
  const long captionFrame = 0x00C00000; // WS_BORDER | WS_DLGFRAME
  const long extendedFrame = 0x00000301; // WS_EX_DLGMODALFRAME | WS_EX_WINDOWEDGE | WS_EX_CLIENTEDGE
  var style = GetWindowLongPtr(handle, styleIndex).ToInt64();
  var extendedStyle = GetWindowLongPtr(handle, extendedStyleIndex).ToInt64();
  if ((style & captionFrame) == 0 && (extendedStyle & extendedFrame) == 0) return;
  SetWindowLongPtr(handle, styleIndex, new IntPtr(style & ~captionFrame));
  SetWindowLongPtr(handle, extendedStyleIndex, new IntPtr(extendedStyle & ~extendedFrame));
  const uint refreshFrame = 0x0037; // Keep bounds, Z order and activation, recalculate the frame.
  SetWindowPos(handle, IntPtr.Zero, 0, 0, 0, 0, refreshFrame);
 }

 public NativeEditorShell(string[] args){
  this.args=args;int index=Array.IndexOf(args,"--pipe");pipe=index>=0&&index+1<args.Length?args[index+1]:throw new ArgumentException("Falta la conexión con WirePulse");
  panel.Title=L10n.Text("WirePulse · Objetos");toolbar.Title=L10n.Text("WirePulse · Herramientas del editor");
  foreach(var window in new[]{panel,toolbar}){window.AppWindow.IsShownInSwitchers=false;if(window.AppWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter presenter){presenter.IsResizable=false;presenter.IsMaximizable=false;presenter.IsMinimizable=false;presenter.IsAlwaysOnTop=true;presenter.SetBorderAndTitleBar(false,false);}HideWindowBorder(window);window.AppWindow.Closing+=async(_,e)=>{if(closing)return;e.Cancel=true;await Cancel();};}
  panelRoot.Background=Brush("#242424");panelRoot.Padding=new Thickness(16);panelRoot.RowSpacing=12;panelRoot.RequestedTheme=ElementTheme.Dark;
  panelRoot.RowDefinitions.Add(new(){Height=GridLength.Auto});panelRoot.RowDefinitions.Add(new(){Height=GridLength.Auto});panelRoot.RowDefinitions.Add(new(){Height=GridLength.Auto});panelRoot.RowDefinitions.Add(new(){Height=new GridLength(1,GridUnitType.Star)});
  var header=new StackPanel{Spacing=6};var title=new TextBlock{Text=L10n.Text("Objetos"),FontSize=22,FontWeight=Microsoft.UI.Text.FontWeights.SemiBold};header.Children.Add(title);header.Children.Add(Label("Arrastra para ordenar · arriba queda delante",true));
  title.PointerPressed+=(_,e)=>{if(e.GetCurrentPoint(title).Properties.IsLeftButtonPressed){ReleaseCapture();SendMessage(WindowNative.GetWindowHandle(panel),0xA1,new IntPtr(2),IntPtr.Zero);}};
  orderActions.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});orderActions.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
  var back=new Button{Content=L10n.Text("Al fondo")};back.Click+=async(_,_)=>await Send(Command("editor-back"));orderActions.Children.Add(back);
  var front=new Button{Content=L10n.Text("Al frente")};front.Click+=async(_,_)=>await Send(Command("editor-front"));Grid.SetColumn(front,1);orderActions.Children.Add(front);
  var layerBlock=new StackPanel{Spacing=8};
  tutorialTitle.FontSize=20;tutorialTitle.FontWeight=Microsoft.UI.Text.FontWeights.SemiBold;
  tutorial.Children.Add(tutorialTitle);tutorial.Children.Add(tutorialImage);tutorial.Children.Add(tutorialHint);tutorial.Children.Add(tutorialReport);
  tutorialProperties.Content=L10n.Text("Ver propiedades del orbe");tutorialProperties.Click+=async(_,_)=>{await Send(Command("editor-tutorial-orb"));ShowProperties();orbModePicker?.StartBringIntoView();orbModePicker?.Focus(FocusState.Programmatic);};tutorial.Children.Add(tutorialProperties);
  tutorialNext.Content=L10n.Text("Siguiente");tutorialNext.Click+=(_,_)=>{tutorialReadyToSave=true;UpdateTutorial(liveTutorialStep);};tutorial.Children.Add(tutorialNext);
  var dismiss=new Button{Content=L10n.Text("Cerrar guía")};dismiss.Click+=(_,_)=>{tutorialDismissed=true;UpdateTutorial(0);};tutorial.Children.Add(dismiss);
  layerBlock.Children.Add(new Border{Padding=new Thickness(10),CornerRadius=new CornerRadius(8),Background=Brush("#202C3A"),Child=tutorial,Visibility=Visibility.Collapsed});
  layerBlock.Children.Add(orderActions);layerBlock.Children.Add(layers);
  panelRoot.Children.Add(header);Grid.SetRow(error,1);panelRoot.Children.Add(error);Grid.SetRow(layerBlock,2);panelRoot.Children.Add(layerBlock);
  var scroll=new ScrollViewer{Content=properties,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
  Grid.SetRow(scroll,3);panelRoot.Children.Add(scroll);
  panelRoot.RowDefinitions.Add(new(){Height=GridLength.Auto});
  var footer=new Grid{ColumnSpacing=8};
  footer.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});
  footer.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
  var footerActions=new StackPanel{Orientation=Orientation.Horizontal,Spacing=6};
  var background=new Button{Content=L10n.Text("Fondo")};
  background.Click+=async(_,_)=>{
    var id=BackgroundId();
    if(id!=null){await Send(Command("editor-select",id:id));ShowProperties();}
  };
  footerActions.Children.Add(background);
  var help=new Button{Content="?"};
  AutomationProperties.SetName(help,L10n.Text("Mostrar instrucciones del editor"));
  ToolTipService.SetToolTip(help,L10n.Text("Mostrar instrucciones del editor"));
  help.Click+=async(_,_)=>await Send(Command("editor-guide"));
  footerActions.Children.Add(help);
  footer.Children.Add(footerActions);
  versionLabel.FontSize=11;versionLabel.Opacity=.65;versionLabel.VerticalAlignment=VerticalAlignment.Center;
  Grid.SetColumn(versionLabel,1);footer.Children.Add(versionLabel);
  Grid.SetRow(footer,4);panelRoot.Children.Add(footer);
  panel.Content=new Grid{Children={panelRoot,timePanel}};
  toolbar.Content=new Border{Background=Brush("#242424"),CornerRadius=new CornerRadius(12),Padding=new Thickness(6),Child=commands,RequestedTheme=ElementTheme.Dark};
  layers.SelectionChanged+=async(_,_)=>{if(!updating&&layers.SelectedItem is ListViewItem row&&row.Tag is string id)await Send(Command("editor-select",id:id));};
  layers.DragItemsStarting+=(_,e)=>{
   if(e.Items.OfType<ListViewItem>().Any(row=>state["items"]!.AsArray().Any(n=>n!["kind"]!.GetValue<string>()=="background"&&n["id"]!.GetValue<string>()==(string)row.Tag)))e.Cancel=true;
  };
  layers.DragItemsCompleted+=async(_,_)=>{
   if(updating)return;
   layerKey="";
   var ids=layers.Items.Cast<ListViewItem>().Select(x=>(string)x.Tag)
    .Concat(state["items"]!.AsArray().Where(x=>x?["kind"]?.GetValue<string>()=="background")
     .Select(x=>x!["id"]!.GetValue<string>()));
   await Send(new(){["op"]="editor-order",["ids"]=new JsonArray(ids.Select(id=>(JsonNode?)JsonValue.Create(id)).ToArray())});
  };
  poll.Tick+=async(_,_)=>{if(closing||busy)return;busy=true;try{Apply(await Request(Command("editor-get")));}catch(Exception ex){if(!HostAlive())CloseAll();else Error(ex.Message);}finally{busy=false;}};
  flush.Tick+=(_,_)=>{if(pending.Count>0&&writes.IsCompleted)writes=Flush();};
  panelRoot.KeyDown+=Keys;commands.KeyDown+=Keys;
 }
 readonly TextBlock versionLabel=new();
 string? BackgroundId()=>state["items"]?.AsArray().FirstOrDefault(n=>n?["kind"]?.GetValue<string>()=="background")?["id"]?.GetValue<string>();
 public async void Start(){try{
  state=await Request(Command("editor-get"));if(state["open"]?.GetValue<bool>()!=true){CloseAll();return;}hostProcess=state["hostProcess"]!.GetValue<int>();
  var screen=state["screen"]!;double scaling=screen["scaling"]!.GetValue<double>();int x=screen["x"]!.GetValue<int>(),y=screen["y"]!.GetValue<int>(),w=screen["width"]!.GetValue<int>(),h=screen["height"]!.GetValue<int>();int margin=(int)Math.Round(16*scaling),width=Math.Min(w-margin*2,(int)Math.Round(340*scaling)),height=Math.Max(240,h-(int)Math.Round(120*scaling));
  panel.AppWindow.MoveAndResize(new Windows.Graphics.RectInt32(x+w-width-margin,y+margin,width,height));int barWidth=Math.Min(w-margin*2,(int)Math.Round(1190*scaling)),barHeight=(int)Math.Round(76*scaling);toolbar.AppWindow.MoveAndResize(new Windows.Graphics.RectInt32(x+(w-barWidth)/2,y+h-barHeight-margin,barWidth,barHeight));
  var owner=new IntPtr(state["owner"]!.GetValue<long>());foreach(var window in new[]{panel,toolbar})SetWindowLongPtr(WindowNative.GetWindowHandle(window),-8,owner);
  BuildToolbar();Apply(state);ShowProperties();toolbar.AppWindow.Show();toolbar.Activate();HideWindowBorder(toolbar);poll.Start();flush.Start();
  int test=Array.IndexOf(args,"--editor-smoke-output");if(test>=0&&test+1<args.Length)await Smoke(args[test+1]);
 }catch(Exception ex){File.WriteAllText(IOPath.Combine(IOPath.GetTempPath(),"WirePulse-editor-error.txt"),ex.ToString());Error(ex.Message);ShowProperties();}}
 bool HostAlive(){try{return hostProcess==0||!Process.GetProcessById(hostProcess).HasExited;}catch{return false;}}
 static SolidColorBrush Brush(string color)=>new(ParseColor(color));
 static Color ParseColor(string color){
  if(!color.StartsWith('#')){if(typeof(Microsoft.UI.Colors).GetProperty(color)?.GetValue(null) is Color named)return named;return Microsoft.UI.Colors.White;}
  string hex=color[1..];if(hex.Length==3)hex=string.Concat(hex.Select(c=>new string(c,2)));if(hex.Length==6)hex="FF"+hex;
  if(hex.Length!=8)throw new ArgumentException("Color inválido");return Color.FromArgb(Convert.ToByte(hex[..2],16),Convert.ToByte(hex.Substring(2,2),16),Convert.ToByte(hex.Substring(4,2),16),Convert.ToByte(hex.Substring(6,2),16));
 }
 static TextBlock Label(string text,bool secondary=false)=>new(){Text=L10n.Text(text),FontSize=secondary?12:14,Foreground=Brush(secondary?"#AAAAAA":"#F2F2F2"),TextWrapping=TextWrapping.Wrap};
 static string Format(double value,double step)=>value.ToString(step<.01?"0.000":step<1?"0.00":"0",CultureInfo.CurrentCulture);
 JsonObject Command(string op,string? key=null,JsonNode? value=null,string? id=null)=>new(){["op"]=op,["key"]=key,["value"]=value,["id"]=id??(selected.Length>0?selected:null)};
 async Task<JsonObject> Request(JsonObject request){await transport.WaitAsync();try{
  using var timeout=new CancellationTokenSource(request["op"]?.GetValue<string>() is "editor-add" or "editor-background-media"?TimeSpan.FromMinutes(3):TimeSpan.FromSeconds(8));
  await using var client=new NamedPipeClientStream(".",pipe,PipeDirection.InOut,PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly);await client.ConnectAsync(timeout.Token);
  using var writer=new StreamWriter(client,new UTF8Encoding(false),leaveOpen:true){AutoFlush=true};using var reader=new StreamReader(client,Encoding.UTF8,leaveOpen:true);await writer.WriteLineAsync(request.ToJsonString());
  var result=JsonNode.Parse(await reader.ReadLineAsync(timeout.Token)??"{}")!.AsObject();if(result["error"] is{} e)throw new InvalidOperationException(e.GetValue<string>());return result;
 }finally{transport.Release();}}
 async Task Send(JsonObject request){try{Apply(await Request(request));}catch(Exception ex){Error(ex.Message);}}
 void Error(string text){error.Title=L10n.Text("No se pudo aplicar el cambio");error.Message=L10n.Text(text);error.Severity=InfoBarSeverity.Error;error.IsOpen=true;}
 async Task Flush(){var batch=pending.Values.ToArray();pending.Clear();foreach(var request in batch)await Send(request);}
 async Task Drain(){await writes;await Flush();}
 void Queue(string op,string key,JsonNode value,string gesture,string? id=null){var request=Command(op,key,value,id);request["gesture"]=gesture;pending[(id??selected)+"/"+key]=request;}
 void Apply(JsonObject snapshot){
  bool locationChanged=state?["gaiaLocation"]?.ToString()!=snapshot["gaiaLocation"]?.ToString();
  state=snapshot;if(snapshot["open"]?.GetValue<bool>()!=true){CloseAll();return;}
  UpdateTutorial(snapshot["tutorial"]?.GetValue<int>()??0);
  updating=true;
  try{
   versionLabel.Text="WirePulse "+snapshot["version"]?.GetValue<string>();
   var items=snapshot["items"]!.AsArray().Where(n=>n?["kind"]?.GetValue<string>()!="background").ToArray();string key=string.Join('|',items.Select(n=>$"{n!["id"]}:{n["name"]}:{n["locked"]}:{n["visible"]}"));string next=snapshot["selectedId"]?.GetValue<string>()??"";
   if(key!=layerKey){layerKey=key;layers.Items.Clear();foreach(var item in items.OfType<JsonObject>()){
    string id=item["id"]!.GetValue<string>();bool locked=item["locked"]!.GetValue<bool>();var row=new Grid{ColumnSpacing=8,Padding=new Thickness(2,4,2,4)};row.ColumnDefinitions.Add(new(){Width=GridLength.Auto});row.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});row.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
    if(item["kind"]!.GetValue<string>()!="background")row.Children.Add(new FontIcon{Glyph="\uE700",FontSize=16,VerticalAlignment=VerticalAlignment.Center});var shown=item["visible"]!.GetValue<bool>();var name=new TextBlock{Text=item["name"]!.GetValue<string>(),Opacity=shown?1:.55};name.TextTrimming=TextTrimming.CharacterEllipsis;name.TextWrapping=TextWrapping.NoWrap;name.VerticalAlignment=VerticalAlignment.Center;Grid.SetColumn(name,1);row.Children.Add(name);
    row.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
    var eye=new Button{Content=new FontIcon{Glyph=shown?"\uE7B3":"\uED1A",FontSize=15},Padding=new Thickness(7)};
    var action=shown?"Ocultar y pausar":"Mostrar y reanudar";
    AutomationProperties.SetName(eye,action+" "+name.Text);
    ToolTipService.SetToolTip(eye,action);
    eye.Click+=async(_,_)=>await Send(Command("editor-property","visible",JsonValue.Create(!shown),id));
    Grid.SetColumn(eye,2);row.Children.Add(eye);
    var padlock=new Button{Content=new FontIcon{Glyph=locked?"\uE72E":"\uE785",FontSize=14},Padding=new Thickness(8)};AutomationProperties.SetName(padlock,(locked?"Desbloquear ":"Bloquear ")+item["name"]!.GetValue<string>());padlock.Click+=async(_,e)=>{await Send(Command("editor-select",id:id));await Send(Command("editor-property","locked",JsonValue.Create(!locked),id));};Grid.SetColumn(padlock,3);row.Children.Add(padlock);layers.Items.Add(new ListViewItem{Content=row,Tag=id,HorizontalContentAlignment=HorizontalAlignment.Stretch});
   }}
   layers.SelectedItem=layers.Items.Cast<ListViewItem>().FirstOrDefault(x=>(string)x.Tag==next);
   foreach(var cmd in commands.PrimaryCommands.OfType<AppBarButton>().Where(b=>b.Label==L10n.Text("Eliminar objeto")||b.Label==L10n.Text("Duplicar")))cmd.IsEnabled=snapshot["selected"]?["kind"]?.GetValue<string>() is string k&&k!="background";
  foreach(var button in orderActions.Children.OfType<Button>())button.IsEnabled=snapshot["selected"]?["kind"]?.GetValue<string>() is string selectedKind&&selectedKind!="background";
   int nextRevision=snapshot["revision"]!.GetValue<int>();if(locationChanged||next!=selected||nextRevision!=revision){selected=next;revision=nextRevision;BuildProperties();}
   if(undoButton!=null)undoButton.IsEnabled=snapshot["canUndo"]!.GetValue<bool>();if(redoButton!=null)redoButton.IsEnabled=snapshot["canRedo"]!.GetValue<bool>();if(snapButton!=null)snapButton.IsChecked=snapshot["snap"]!.GetValue<bool>();
  }finally{updating=false;}
  if(snapshot["closeRequested"]?.GetValue<bool>()==true&&!confirming)_=Cancel();
 }
 AppBarButton Action(string label,string glyph,Func<Task> action){var button=new AppBarButton{Label=L10n.Text(label),Icon=new FontIcon{Glyph=glyph},IsCompact=false};button.Click+=async(_,_)=>{await Drain();await action();};commands.PrimaryCommands.Add(button);return button;}
 void UpdateTutorial(int step){
  liveTutorialStep=step;
  if(step<2)tutorialReadyToSave=false;
  if(tutorialDismissed)step=0;
  if(step==2&&tutorialReadyToSave)step=3;
  if(step==tutorialStep)return;
  tutorialStep=step;
  ((Border)tutorial.Parent).Visibility=step==0?Visibility.Collapsed:Visibility.Visible;
  if(tutorialAdd!=null)tutorialAdd.Background=step==1?Brush("#007AFF"):null;
  if(tutorialSave!=null)AutomationProperties.SetHelpText(tutorialSave,step==3?L10n.Text("Arrastra el orbe para colocarlo y pulsa «Guardar diseño»."):"");
  if(step==0)return;
  tutorialTitle.Text=L10n.Text(step switch{1=>"Añade tu primer orbe",2=>"Personaliza el orbe",_=>"Guardar diseño"});
  tutorialHint.Text=L10n.Text(step switch{1=>"Abre «Añadir» en la barra inferior y elige «Orbe».",2=>"En Propiedades, elige Original u Orbe con imagen. Prueba el color y el gradiente en Original, o elige una imagen y ajusta la opacidad. Con Canal de audio eliges si reacciona al lado izquierdo, al derecho o a ambos.",_=>"Ctrl + arrastrar mueve el lienzo. Ctrl + rueda cambia el zoom. Haz clic derecho sobre el orbe ya seleccionado para que el marco se vuelva naranja y el zoom cambie su tamaño. Arrastra el punto para girarlo. El fondo se edita al final de Objetos. Pulsa «Guardar diseño»."});
  tutorialReport.Visibility=step==3?Visibility.Visible:Visibility.Collapsed;
  tutorialNext.Visibility=tutorialProperties.Visibility=step==2?Visibility.Visible:Visibility.Collapsed;
  string photo=step switch{1=>"tutorial-win-add.png",2=>"tutorial-win-orb.png",_=>"tutorial-win-save.png"};
  var asset=IOPath.GetFullPath(IOPath.Combine(AppContext.BaseDirectory,"..","Assets",photo));
  tutorialImage.Visibility=File.Exists(asset)?Visibility.Visible:Visibility.Collapsed;
  tutorialImage.Source=tutorialImage.Visibility==Visibility.Visible?new Microsoft.UI.Xaml.Media.Imaging.BitmapImage(new Uri(asset)):null;
 }
 void BuildToolbar(){
  commands.PrimaryCommands.Clear();bool guided=state["tutorial"]?.GetValue<int>()>0;var add=new AppBarButton{Label=L10n.Text("Añadir"),Icon=new SymbolIcon(Symbol.Add)};var menu=new MenuFlyout();foreach(var pair in state["kinds"]!.AsObject()){string kind=pair.Key;var item=new MenuFlyoutItem{Text=L10n.Text(pair.Value!.GetValue<string>()),IsEnabled=(kind!="avatar"||state["avatarReady"]?.GetValue<bool>()==true)&&(!guided||kind=="orb")};item.Click+=async(_,_)=>await Add(kind);menu.Items.Add(item);}var folder=new MenuFlyoutItem{Text=L10n.Text("Widget desde carpeta…"),IsEnabled=!guided};folder.Click+=async(_,_)=>await Add("widget",true);menu.Items.Add(folder);add.Flyout=menu;commands.PrimaryCommands.Add(add);tutorialAdd=add;
  undoButton=Action("Deshacer","\uE7A7",()=>Send(Command("editor-undo")));redoButton=Action("Rehacer","\uE7A6",()=>Send(Command("editor-redo")));
  snapButton=new AppBarToggleButton{Label=L10n.Text("Magnetismo"),Icon=new FontIcon{Glyph="\uE8A9"},IsChecked=state["snap"]!.GetValue<bool>()};snapButton.Click+=async(_,_)=>{if(!updating)await Send(Command("editor-snap",value:JsonValue.Create(snapButton.IsChecked==true)));};commands.PrimaryCommands.Add(snapButton);Action("Duplicar","\uE8C8",()=>Send(Command("editor-duplicate")));
  Action("Eliminar objeto","\uE74D",()=>Send(Command("editor-delete")));Action("Propiedades","\uE713",()=>{ToggleProperties();return Task.CompletedTask;});Action("Cancelar","\uE711",Cancel);
  if(!guided)Action("TimePulse","\uE81C",BrowseHistory);var save=Action("Guardar diseño","\uE74E",async()=>{await Send(Command("editor-save"));});save.Background=Brush("#007AFF");save.Foreground=Brush("#FFFFFF");tutorialSave=save;
 }
 async Task Add(string kind,bool folder=false){try{
  var request=Command("editor-add");request["kind"]=kind;if(kind is "image" or "widget"){
   string? path;if(folder){var picker=new FolderPicker();InitializeWithWindow.Initialize(picker,WindowNative.GetWindowHandle(panel));picker.FileTypeFilter.Add("*");path=(await picker.PickSingleFolderAsync())?.Path;}
   else{var picker=new FileOpenPicker();InitializeWithWindow.Initialize(picker,WindowNative.GetWindowHandle(panel));foreach(var extension in kind=="image"?new[]{".png",".jpg",".jpeg",".webp",".bmp",".gif"}:new[]{".html",".htm",".zip"})picker.FileTypeFilter.Add(extension);path=(await picker.PickSingleFileAsync())?.Path;}
   if(path==null)return;request["path"]=path;
  }await Drain();await Send(request);
 }catch(Exception ex){Error(ex.Message);}}
 void Toggle(string label,bool value,string key,bool style=false){var control=new ToggleSwitch{Header=L10n.Text(label),IsOn=value,OnContent=L10n.Text("Activado"),OffContent=L10n.Text("Desactivado")};control.Toggled+=async(_,_)=>{if(!updating)await Send(Command(style?"editor-style":"editor-property",key,JsonValue.Create(control.IsOn)));};properties.Children.Add(control);}
 void Range(string title,string key,double value,double min,double max,double step,bool style){
  var stack=new StackPanel{Spacing=4};var header=new Grid();header.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});header.ColumnDefinitions.Add(new(){Width=GridLength.Auto});header.Children.Add(Label(title));var number=Label(Format(value,step),true);Grid.SetColumn(number,1);header.Children.Add(number);stack.Children.Add(header);
  var slider=new WheelSafeSlider{Minimum=min,Maximum=max,StepFrequency=step,Value=value};AutomationProperties.SetName(slider,L10n.Text(title));slider.Resources["SliderTrackValueFill"]=Brush("#007AFF");slider.Resources["SliderThumbBackground"]=Brush("#007AFF");string? gesture=null;
  slider.AddHandler(UIElement.PointerPressedEvent,new PointerEventHandler((_,_)=>gesture=Guid.NewGuid().ToString("N")),true);slider.AddHandler(UIElement.PointerReleasedEvent,new PointerEventHandler((_,_)=>gesture=null),true);slider.PointerCaptureLost+=(_,_)=>gesture=null;
  slider.ValueChanged+=(_,_)=>{number.Text=Format(slider.Value,step);if(!updating)Queue(style?"editor-style":"editor-property",key,JsonValue.Create(slider.Value)!,gesture??Guid.NewGuid().ToString("N"));};stack.Children.Add(slider);properties.Children.Add(stack);
 }
 void TextInput(string label,string key,string value,bool multiline=false){var stack=new StackPanel{Spacing=6};stack.Children.Add(Label(label));var box=new TextBox{Text=value,AcceptsReturn=multiline,TextWrapping=multiline?TextWrapping.Wrap:TextWrapping.NoWrap};box.LostFocus+=async(_,_)=>{if(box.Text!=value){value=box.Text;await Send(Command("editor-property",key,JsonValue.Create(box.Text)));}};stack.Children.Add(box);properties.Children.Add(stack);}
 void ColorInput(string title,string key,string color,bool style,bool allowGradient=true){string targetId=selected;
  var grid=new Grid{ColumnSpacing=10};grid.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});grid.ColumnDefinitions.Add(new(){Width=GridLength.Auto});var label=Label(title);label.VerticalAlignment=VerticalAlignment.Center;grid.Children.Add(label);
  var swatch=new Border{Width=38,Height=20,CornerRadius=new CornerRadius(6),Background=Brush(color)};var button=new Button{Content=swatch};AutomationProperties.SetName(button,L10n.Text(title));button.Click+=async(_,_)=>{try{var picker=new ColorPicker{Color=ParseColor(color),IsAlphaEnabled=true,IsMoreButtonVisible=false};var dialog=new ContentDialog{Title=L10n.Text(title),Content=picker,PrimaryButtonText=L10n.Text("Aplicar"),CloseButtonText=L10n.Text("Cancelar"),DefaultButton=ContentDialogButton.Primary,XamlRoot=panelRoot.XamlRoot};string id=selected;if(await dialog.ShowAsync()==ContentDialogResult.Primary){var c=picker.Color;color=$"#{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}";swatch.Background=Brush(color);await Send(Command(style?"editor-style":"editor-property",key,JsonValue.Create(color),id));}}catch(Exception ex){Error(ex.Message);}};Grid.SetColumn(button,1);grid.Children.Add(button);properties.Children.Add(grid);if(allowGradient)properties.Children.Add(GradientControls.Create(state["selected"]?["gradients"]?[key]?.AsObject(),()=>panelRoot.XamlRoot,(g,gesture)=>Queue("editor-gradient",key,g,gesture??Guid.NewGuid().ToString("N"),targetId),Error,color,gradientState:on=>grid.Visibility=on?Visibility.Collapsed:Visibility.Visible,inline:true));
 }
 void BuildProperties(){
  orbModePicker=null;properties.Children.Clear();if(state["selected"] is not JsonObject item){properties.Children.Add(Label("Selecciona un objeto para editarlo. Arrastra sus bordes para cambiar el tamaño.",true));return;}
  string kind=item["kind"]!.GetValue<string>();
  properties.Children.Add(Label("Propiedades generales"));
  var restore = new Button { Content = L10n.Text("Restaurar diales") };
  restore.Click += async (_,_) => {await Drain();await Send(Command("editor-restore-dials", id:item["id"]!.GetValue<string>()));BuildProperties();};
  properties.Children.Add(restore);
  if(kind!="background"&&item["locked"]?.GetValue<bool>()!=true&&state["transferDisplays"] is JsonArray {Count:>0} destinations){
   foreach(var copy in new[]{false,true}){
    var flyout=new MenuFlyout();
    foreach(var value in destinations){
     string display=value!.GetValue<string>();
     var destination=new MenuFlyoutItem{Text=display};
     destination.Click+=async(_,_)=>{await Drain();await Send(Command(copy?"editor-copy-display":"editor-move-display",value:JsonValue.Create(display),id:item["id"]!.GetValue<string>()));};
     flyout.Items.Add(destination);
    }
    properties.Children.Add(new Button{Content=L10n.Text(copy?"Copiar a otra pantalla":"Mover a otra pantalla"),Flyout=flyout});
   }
  }
  TextInput("Nombre","name",item["name"]!.GetValue<string>());Toggle("Visible",item["visible"]!.GetValue<bool>(),"visible");if(kind!="background"){Toggle("Bloquear posición",item["locked"]!.GetValue<bool>(),"locked");Toggle("Mantener proporciones",item["keepAspect"]!.GetValue<bool>(),"keepAspect");
  var controls=new Grid{ColumnSpacing=6,RowSpacing=6};for(int c=0;c<3;c++)controls.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});for(int r=0;r<3;r++)controls.RowDefinitions.Add(new(){Height=GridLength.Auto});
  void Control(string label,int row,int column,Func<Task> action,string? description=null){var button=new Button{Content=L10n.Text(label),HorizontalAlignment=HorizontalAlignment.Stretch};if(description!=null){AutomationProperties.SetName(button,L10n.Text(description));ToolTipService.SetToolTip(button,L10n.Text(description));}button.Click+=async(_,_)=>{await Drain();await action();};Grid.SetRow(button,row);Grid.SetColumn(button,column);controls.Children.Add(button);}
  double angle=item["rotation"]!.GetValue<double>();
  Control("↶ 90°",0,0,()=>Send(Command("editor-property","rotation",JsonValue.Create(angle-90))));
  Control("↑",0,1,()=>Send(Command("editor-flip",key:"up")),"Invertir arriba");
  Control("↷ 90°",0,2,()=>Send(Command("editor-property","rotation",JsonValue.Create(angle+90))));
  Control("←",1,0,()=>Send(Command("editor-flip",key:"left")),"Invertir a la izquierda");
  Control("→",1,2,()=>Send(Command("editor-flip",key:"right")),"Invertir a la derecha");
  Control("Centrar",2,0,()=>Send(Command("editor-center")));
  Control("↓",2,1,()=>Send(Command("editor-flip",key:"down")),"Invertir abajo");
  Control("Encajar",2,2,()=>Send(Command("editor-fit")));
  properties.Children.Add(controls);}
  Range("Opacidad","opacity",item["opacity"]!.GetValue<double>(),0,1,.01,false);
  properties.Children.Add(Label("Apariencia y comportamiento"));
  if(kind=="text"){TextInput("Texto","text",item["text"]!.GetValue<string>(),true);ColorInput("Color del texto","color",item["color"]!.GetValue<string>(),false);}
  if(kind is "text" or "clock" or "lyrics"){properties.Children.Add(Label("Fuente"));using var fonts=Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Fonts");var names=new[]{"System","Segoe UI","Arial","Consolas"}.Concat(fonts?.GetValueNames().Select(x=>x.Replace(" (TrueType)","").Replace(" (OpenType)",""))??[]).Distinct().Order().ToArray();var picker=new ComboBox{ItemTemplate=LocalizedChoices.Template,ItemsSource=names,SelectedItem=item["font"]!.GetValue<string>(),HorizontalAlignment=HorizontalAlignment.Stretch};picker.SelectionChanged+=async(_,_)=>{if(!updating&&picker.SelectedItem is string font)await Send(Command("editor-property","font",JsonValue.Create(font)));};properties.Children.Add(picker);}
  void Choice(string label,string key,string[] ids,string[] names){properties.Children.Add(Label(label));var choice=new ComboBox{ItemsSource=names,ItemTemplate=LocalizedChoices.Template,SelectedIndex=Array.IndexOf(ids,item[key]?.GetValue<string>()??ids[0]),HorizontalAlignment=HorizontalAlignment.Stretch};choice.SelectionChanged+=async(_,_)=>{if(!updating&&choice.SelectedIndex>=0)await Send(Command("editor-property",key,JsonValue.Create(ids[choice.SelectedIndex])));};properties.Children.Add(choice);if(key=="orbMode")orbModePicker=choice;}
  if(kind=="card"){properties.Children.Add(Label("Leer metadatos de"));var sources=new[]{"Automático","Ninguno","Apple Music","Spotify","Cider"};var source=new ComboBox{ItemsSource=sources,ItemTemplate=LocalizedChoices.Template,SelectedItem=state["mediaSource"]?.GetValue<string>()??"Automático",HorizontalAlignment=HorizontalAlignment.Stretch};source.SelectionChanged+=async(_,_)=>{if(!updating&&source.SelectedItem is string value)await Send(Command("editor-media-source",value:JsonValue.Create(value)));};properties.Children.Add(source);}
  if(kind=="background")Choice("Tipo de fondo","backgroundMode",["stars","mesh","neko","aurora","gaia","cover","custom","media","desktop"],["Estrellas","Malla","Neko Rain","Aurora","Gaia","Gradiente de portada","Gradiente personalizado","Foto/Video","Fondo del sistema"]);
  if(kind=="background"&&item["backgroundMode"]?.GetValue<string>()=="custom"){
   string target=selected;
   properties.Children.Add(GradientControls.Create(item["gradients"]?["color"]?.AsObject(),()=>panelRoot.XamlRoot,
    (g,gesture)=>Queue("editor-gradient","color",g,gesture??Guid.NewGuid().ToString("N"),target),Error,"#361870",true,inline:true));
  }
  if(kind=="background"&&item["backgroundMode"]?.GetValue<string>()=="media"){
   string id=item["id"]!.GetValue<string>();
   string path=item["asset"]?.GetValue<string>()??"";
   properties.Children.Add(path.Length>0?new TextBlock{Text=System.IO.Path.GetFileName(path),TextWrapping=TextWrapping.Wrap}:Label("Sin archivo",true));
   var choose=new Button{Content=L10n.Text("Elegir archivo…")};
   choose.Click+=async(_,_)=>{try{
    var picker=new FileOpenPicker();InitializeWithWindow.Initialize(picker,WindowNative.GetWindowHandle(panel));
    foreach(var ext in new[]{".png",".jpg",".jpeg",".webp",".bmp",".gif",".mp4",".m4v",".mov",".wmv",".avi",".webm",".mkv"})picker.FileTypeFilter.Add(ext);
    if(await picker.PickSingleFileAsync() is not{} file)return;
    var request=Command("editor-background-media",id:id);request["path"]=file.Path;await Drain();await Send(request);
   }catch(Exception e){Error(e.Message);}};
   properties.Children.Add(choose);
   if(path.Length>0){
    var clear=new Button{Content=L10n.Text("Quitar fondo")};
    clear.Click+=async(_,_)=>{var request=Command("editor-background-media",id:id);request["asset"]="";await Drain();await Send(request);};
    properties.Children.Add(clear);
   }
   properties.Children.Add(Label("Los vídeos se reproducen en bucle y sin audio.",true));
  }
  if(kind=="background"&&item["backgroundMode"]?.GetValue<string>() is "media" or "desktop"){
   Range("Oscurecer fondo","mediaDim",item["mediaDim"]?.GetValue<double>()??0,0,100,1,false);
   Toggle("Pulso de brillo",item["mediaPulse"]?.GetValue<bool>()==true,"mediaPulse");
   Range("Intensidad del pulso","mediaPulseIntensity",item["mediaPulseIntensity"]?.GetValue<double>()??45,0,100,1,false);
  }
  if(kind=="background"&&item["backgroundMode"]?.GetValue<string>() is "cover" or "custom"){
   Range("Brillo del gradiente","coverBrightness",item["coverBrightness"]?.GetValue<double>()??80,0,100,1,false);
   Range("Velocidad de animación","gradientSpeed",item["gradientSpeed"]?.GetValue<double>()??1,.1,3,.1,false);
  }
  if(kind is "orb" or "spectrum")Choice("Canal de audio","audioChannel",["both","left","right"],["Ambos","Izquierdo","Derecho"]);
  if(kind=="spectrum"){
   Choice("Tipo de espectro","spectrumMode",["original","minimal"],["Original","Minimalista"]);
   if(item["spectrumMode"]?.GetValue<string>()=="minimal")ColorInput("Color minimalista","color",item["color"]!.GetValue<string>(),false,allowGradient:false);
  }
  if(kind=="orb"){
   Choice("Tipo de orbe","orbMode",["original","image"],["Original","Orbe con imagen"]);
   var textureButton=new Button{Content=L10n.Text("Elegir textura…")};
   textureButton.Click+=async(_,_)=>{try{
    var picker=new FileOpenPicker();InitializeWithWindow.Initialize(picker,WindowNative.GetWindowHandle(panel));
    foreach(var ext in new[]{".png",".jpg",".jpeg",".webp",".bmp"})picker.FileTypeFilter.Add(ext);
    if(await picker.PickSingleFileAsync() is not{} file)return;
    var request=Command("editor-texture");request["path"]=file.Path;request["id"]=item["id"]?.DeepClone();await Send(request);
   }catch(Exception e){Error(e.Message);}};if(item["orbMode"]?.GetValue<string>()=="image")properties.Children.Add(textureButton);
  }
  if(kind=="lyrics"){
   Toggle("Ocultar si no se encuentra la letra",item["hideMissingLyrics"]?.GetValue<bool>()==true,"hideMissingLyrics");
   Range("Tamaño de texto (0 = automático)","textSize",item["textSize"]?.GetValue<double>()??0,0,512,1,false);
   ColorInput("Color del texto","color",item["color"]!.GetValue<string>(),false);
  }
  string group=kind switch{"avatar"=>"Avatar 3D","background" when item["backgroundMode"]?.GetValue<string>()=="gaia"=>"Gaia","orb"=>"Orbe","spectrum"=>"Espectro","card"=>"Tarjeta","clock"=>"Reloj","stars" or "mesh" or "background"=>"Fondo animado",_=>""};
  if(group=="Gaia"){
   var location=new ToggleSwitch{Header="Ubicación · solo esta sesión",IsOn=state["gaiaLocation"]?.GetValue<string>()=="on",OnContent="Activada",OffContent="Desactivada"};
   location.Toggled+=async(_,_)=>{if(!updating)await Send(Command("editor-gaia-location"));};
   properties.Children.Add(location);
   properties.Children.Add(Label("El director automático centra el planeta. La posición X/Y solo se aplica en modo manual.",true));
  }
  foreach(var spec in state["specs"]!.AsArray().OfType<JsonObject>().Where(s=>s["group"]!.GetValue<string>()==group)){
   string key=spec["key"]!.GetValue<string>(),title=spec["title"]!.GetValue<string>(),type=spec["kind"]!.GetValue<string>();var value=item["style"]?[key]??state["defaults"]?[key]??spec["value"];
   if(key is "aShader" or "aState"){
    properties.Children.Add(Label(title));
    string[] names=key=="aState"?["Automático","Reposo","Sentado","Escucha","Ritmo","Entusiasmo","Baile aleatorio","Cansancio","Sueño","Despertar","Baile 1","Baile 2","Breakdance"]:["Sin iluminación","Canal Mii","Wii Play","Resort","Wii Room","Simple","3DS","Wii U","Switch"];
    var choice=new ComboBox{ItemsSource=names,ItemTemplate=LocalizedChoices.Template,SelectedIndex=Math.Clamp((int)(value?.GetValue<double>()??(key=="aState"?0:8)),0,names.Length-1),HorizontalAlignment=HorizontalAlignment.Stretch};
    choice.SelectionChanged+=async(_,_)=>{if(!updating&&choice.SelectedIndex>=0)await Send(Command("editor-style",key,JsonValue.Create((double)choice.SelectedIndex)));};
    properties.Children.Add(choice);
   }
   else if(type=="slider")Range(title,key,value?.GetValue<double>()??0,spec["min"]!.GetValue<double>(),spec["max"]!.GetValue<double>(),spec["step"]!.GetValue<double>(),true);
   else if(type=="color")ColorInput(title,key,value?.GetValue<string>()??"#FFFFFF",true);
   else if(type is "bool" or "toggle"){bool on=value is JsonValue v&&(v.TryGetValue<bool>(out bool b)?b:v.TryGetValue<double>(out var n)&&n>.5);Toggle(title,on,key,true);}
  }
  if(kind=="text"){
   Range("Tamaño de texto (0 = automático)","textSize",item["textSize"]?.GetValue<double>()??0,0,512,1,false);Toggle("Negrita",item["textBold"]?.GetValue<bool>()==true,"textBold");Toggle("Cursiva",item["textItalic"]?.GetValue<bool>()==true,"textItalic");
   Choice("Alineación","textAlign",["left","center","right"],["Izquierda","Centro","Derecha"]);Choice("Animación de texto","textAnimation",["none","float","pulse","typewriter","scroll"],["Sin animación","Flotar","Pulso","Máquina de escribir","Desplazar"]);
   Range("Velocidad de animación","textSpeed",item["textSpeed"]?.GetValue<double>()??1,.1,5,.1,false);Range("Distancia de animación","textDistance",item["textDistance"]?.GetValue<double>()??12,0,200,1,false);
  }
 }
 async Task Cancel(){if(closing||confirming)return;confirming=true;try{await Drain();state=await Request(Command("editor-get"));bool discard=true;if(state["dirty"]?.GetValue<bool>()==true){panel.Activate();var dialog=new ContentDialog{Title=L10n.Text("¿Descartar los cambios del diseño?"),Content=L10n.Text("Los cambios todavía no se han guardado."),PrimaryButtonText=L10n.Text("Descartar"),CloseButtonText=L10n.Text("Seguir editando"),DefaultButton=ContentDialogButton.Close,XamlRoot=panelRoot.XamlRoot};discard=await dialog.ShowAsync()==ContentDialogResult.Primary;}if(discard)await Send(Command("editor-discard"));else await Send(Command("editor-continue"));}catch(Exception ex){if(!HostAlive())CloseAll();else Error(ex.Message);}finally{confirming=false;}}
 async void Keys(object sender,KeyRoutedEventArgs e){
  bool control=Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(Windows.System.VirtualKey.Control).HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down);
  if(e.Key==Windows.System.VirtualKey.Escape){e.Handled=true;await Cancel();return;}if(!control)return;
  if(e.Key==Windows.System.VirtualKey.S){e.Handled=true;await Drain();await Send(Command("editor-save"));}
  else if(e.OriginalSource is not TextBox&&e.Key is Windows.System.VirtualKey.Z or Windows.System.VirtualKey.Y){e.Handled=true;await Drain();await Send(Command(e.Key==Windows.System.VirtualKey.Z?"editor-undo":"editor-redo"));}
 }
 void ToggleProperties(){if(IsWindowVisible(WindowNative.GetWindowHandle(panel))){panel.AppWindow.Hide();WritePanelStatus();}else ShowProperties();}
 void ShowProperties(){panel.AppWindow.Show();SetWindowPos(WindowNative.GetWindowHandle(panel),new IntPtr(-1),0,0,0,0,0x0013);panel.Activate();HideWindowBorder(panel);WritePanelStatus();}
 void WritePanelStatus(){try{File.WriteAllText(IOPath.Combine(IOPath.GetTempPath(),"WirePulse-editor-state.json"),new JsonObject{["visible"]=IsWindowVisible(WindowNative.GetWindowHandle(panel)),["x"]=panel.AppWindow.Position.X,["y"]=panel.AppWindow.Position.Y,["width"]=panel.AppWindow.Size.Width,["height"]=panel.AppWindow.Size.Height,["selected"]=selected,["controls"]=properties.Children.Count,["error"]=error.IsOpen?error.Message:null}.ToJsonString());}catch{}}
 void CloseAll(){if(closing)return;closing=true;poll.Stop();flush.Stop();panel.Close();toolbar.Close();}
}
