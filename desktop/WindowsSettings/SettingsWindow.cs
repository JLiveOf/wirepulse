using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Shapes;
using Microsoft.UI.Xaml.Markup;
using System.Diagnostics;
using System.Globalization;
using System.IO.Pipes;
using System.Text;
using System.Text.Json.Nodes;
using Windows.Storage.Pickers;
using Windows.UI;
using WinRT.Interop;
namespace WirePulse.WindowsSettings;

sealed partial class SettingsWindow:Window {
 static readonly string[] Groups=["Audio","Conexiones de terceros","Rendimiento","Estadísticas técnicas","Inicio","Zona de peligro"];
 static readonly HashSet<string> LayoutKeys=["sphereX","sphereY","radius","spectrumX","spectrumY","spectrumWidth","spectrumHeight","cardX","cardY","cardscale","clockX","clockY","clocksize"];
 readonly TextBlock versionLabel=new(){HorizontalAlignment=HorizontalAlignment.Right, Margin=new Thickness(12,5,16,8),FontSize=12};
 readonly string pipe;readonly SemaphoreSlim connection=new(1);readonly NavigationView navigation=new();StackPanel content=new(){Spacing=22};
 readonly ContentControl pageHost=new(){HorizontalContentAlignment=HorizontalAlignment.Stretch,VerticalContentAlignment=VerticalAlignment.Stretch,ContentTransitions=new TransitionCollection{new EntranceThemeTransition{FromHorizontalOffset=0,FromVerticalOffset=28}}};
 readonly ComboBox displays=new(){MinWidth=220,HorizontalAlignment=HorizontalAlignment.Right};readonly CheckBox independent=new(){Content=L10n.Text("Ajustar cada pantalla por separado")};
 const double HeadingInset=12;
 readonly TextBlock heading=new(){Text=L10n.Text("Audio"),FontSize=26,FontWeight=Microsoft.UI.Text.FontWeights.SemiBold,Margin=new Thickness(HeadingInset,14,0,0)};readonly InfoBar message=new(){IsOpen=false,IsClosable=true,Margin=new Thickness(28,0,28,8)};
 readonly DispatcherTimer poll=new(){Interval=TimeSpan.FromMilliseconds(300)},flush=new(){Interval=TimeSpan.FromMilliseconds(60)};
 readonly Dictionary<string,JsonObject> pending=[];readonly Rectangle[] meters=new Rectangle[64];
 Task sliderWrites=Task.CompletedTask;JsonObject state=new();string group="Audio",profile="";bool loading=true,closed,polling,closing;TextBlock? updateStatus;TextBlock? audioStatus,fftStatus,analysisText,tempo,performance,mediaStatus;Button? audioButton;
 public SettingsWindow(string[] args){
  int index=Array.IndexOf(args,"--pipe");pipe=index>=0&&index+1<args.Length?args[index+1]:"";
  Title=L10n.Text("WirePulse Hibiki Prototype 023 · Ajustes");AppWindow.Resize(new Windows.Graphics.SizeInt32(1080,850));
  var iconFile=System.IO.Path.GetFullPath(System.IO.Path.Combine(AppContext.BaseDirectory,"..","Assets","HibikiRounded.ico"));
  if(System.IO.File.Exists(iconFile))AppWindow.SetIcon(iconFile);
  if(Microsoft.UI.Composition.SystemBackdrops.MicaController.IsSupported())SystemBackdrop=new MicaBackdrop();
  var root=new Grid{Background=Brush("#1C1C1C"),RequestedTheme=ElementTheme.Dark};root.RowDefinitions.Add(new(){Height=new GridLength(48)});root.RowDefinitions.Add(new(){Height=GridLength.Auto});root.RowDefinitions.Add(new(){Height=GridLength.Auto});root.RowDefinitions.Add(new(){Height=new GridLength(1,GridUnitType.Star)});
  var title=new Grid{Padding=new Thickness(20,0,140,0),Background=Brush("#242424")};title.Children.Add(new TextBlock{Text=L10n.Text("WirePulse · Hibiki Prototype 023"),VerticalAlignment=VerticalAlignment.Center,FontSize=14,FontWeight=Microsoft.UI.Text.FontWeights.SemiBold});root.Children.Add(title);ExtendsContentIntoTitleBar=true;SetTitleBar(title);
  var screenBar=new Grid{Padding=new Thickness(24,12,24,12),ColumnSpacing=16,Background=Brush("#202020")};screenBar.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});screenBar.ColumnDefinitions.Add(new(){Width=GridLength.Auto});var screenTools=new StackPanel{Orientation=Orientation.Horizontal,Spacing=10};screenTools.Children.Add(independent);screenTools.Children.Add(Button("Editar escritorio…",()=>_=Apply(Command("edit"))));screenTools.Children.Add(Button("Importar layout…",()=>_=TransferLayout(true)));screenTools.Children.Add(Button("Exportar…",()=>_=ExportDesign()));screenBar.Children.Add(screenTools);Grid.SetColumn(displays,1);screenBar.Children.Add(displays);Grid.SetRow(screenBar,1);root.Children.Add(screenBar);Grid.SetRow(message,2);root.Children.Add(message);
  navigation.Resources["NavigationViewItemBackgroundSelected"]=Brush("#007AFF");navigation.Resources["NavigationViewItemBackgroundSelectedPointerOver"]=Brush("#1686FF");navigation.Resources["NavigationViewItemBackgroundSelectedPressed"]=Brush("#006BDD");
  navigation.IsSettingsVisible=false;navigation.IsBackButtonVisible=NavigationViewBackButtonVisible.Collapsed;navigation.PaneDisplayMode=NavigationViewPaneDisplayMode.Left;navigation.OpenPaneLength=210;navigation.IsPaneToggleButtonVisible=true;
  foreach(string name in Groups){var item=new NavigationViewItem{Content=CategoryContent(name),Tag=name};AutomationProperties.SetName(item,L10n.Text(name));navigation.MenuItems.Add(item);}
  var footer=new StackPanel{Spacing=4,Padding=new Thickness(10,8,10,12)};
  footer.Children.Add(SidebarButton("Apoyar en Ko-fi","kofi",()=>_=Apply(Command("support-ko-fi"))));
  if(System.IO.Directory.Exists(System.IO.Path.Combine(AppContext.BaseDirectory,"..","Legal"))){
   footer.Children.Add(SidebarButton("Privacidad y licencias","legal",ShowLegal));
  }
  footer.Children.Add(SidebarButton("Reportar un error en GitHub","github",()=>_=Apply(Command("report-bug"))));
  navigation.PaneFooter=footer;
  navigation.Content=pageHost;Grid.SetRow(navigation,3);root.Children.Add(navigation);
  root.RowDefinitions.Add(new(){Height=GridLength.Auto});
  versionLabel.Foreground=Brush("#A4A4A4");
  Grid.SetRow(versionLabel,4);root.Children.Add(versionLabel);
  Content=root;
  navigation.SelectionChanged+=(_,e)=>{if(e.SelectedItem is NavigationViewItem item){group=(string)item.Tag;foreach(var entry in navigation.MenuItems.Cast<NavigationViewItem>()){if(entry.Content is StackPanel row&&row.Children[0] is Viewbox icon&&icon.Child is Microsoft.UI.Xaml.Shapes.Path path)path.Stroke=Brush(ReferenceEquals(entry,item)?"#FFFFFF":"#1598FF");}BuildPage(navigating:true);}};
  independent.Checked+=async(_,_)=>await SetIndependent(true);independent.Unchecked+=async(_,_)=>await SetIndependent(false);displays.SelectionChanged+=(_,_)=>{if(loading)return;profile=displays.SelectedItem?.ToString()??"";BuildPage();};
  int pollTimeouts=0;
  const string pollWarning="El fondo tarda en responder. Reintentando…";
  poll.Tick+=async(_,_)=>{if(polling||closed||closing||(AppWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter p&&p.State==Microsoft.UI.Windowing.OverlappedPresenterState.Minimized))return;polling=true;try{bool? previous=CurrentSettings["scene"]?.GetValue<bool>();state=await Request(new(){["op"]="get"});if(previous!=CurrentSettings["scene"]?.GetValue<bool>())BuildPage();else UpdateLive();
   pollTimeouts=0;
   if(message.IsOpen&&message.Title==L10n.Text(pollWarning))message.IsOpen=false;
  }catch(OperationCanceledException){
   // A passive refresh does not apply changes. Retry without hiding write failures.
   if(++pollTimeouts>=2&&!message.IsOpen&&!closed&&!closing){
    message.Title=L10n.Text(pollWarning);message.Message="";message.Severity=InfoBarSeverity.Warning;message.IsOpen=true;
   }
  }catch(Exception ex){Error(ex.Message);}finally{polling=false;}};
  flush.Tick+=(_,_)=>{if(pending.Count>0&&sliderWrites.IsCompleted)sliderWrites=FlushSliders();};
  AppWindow.Closing+=async(_,e)=>{if(closing||(pending.Count==0&&sliderWrites.IsCompleted))return;e.Cancel=true;closing=true;flush.Stop();await sliderWrites;await FlushSliders();Close();};
  Closed+=(_,_)=>{legalWindow?.Close();closed=true;CompositionTarget.Rendering-=RenderMeters;meterReader?.Dispose();poll.Stop();flush.Stop();pending.Clear();};
  root.Loaded+=async(_,_)=>{try{state=await Request(new(){["op"]="get"});versionLabel.Text="WirePulse "+(state["updates"]?["installed"]?.GetValue<string>()??"");SyncDisplays();loading=false;navigation.SelectedItem=navigation.MenuItems[0];flush.Start();int smoke=Array.IndexOf(args,"--smoke-output");if(smoke>=0&&smoke+1<args.Length)await RunSmokeTest(args[smoke+1]);else poll.Start();}catch(Exception ex){loading=false;Error(ex.Message);}};
 }
 static SolidColorBrush Brush(string hex){hex=hex.TrimStart('#');return new(Color.FromArgb(255,Convert.ToByte(hex[..2],16),Convert.ToByte(hex.Substring(2,2),16),Convert.ToByte(hex.Substring(4,2),16)));}
 static UIElement CategoryContent(string name){
  string data=name switch{
   "Zona de peligro"=>"M12,2 L23,21 L1,21 Z M12,8 L12,14 M12,17 L12,18",
   "Audio"=>"M2,9 L2,15 M6,5 L6,19 M10,2 L10,22 M14,7 L14,17 M18,4 L18,20 M22,10 L22,14",
   "Fondo"=>"M3,3 L21,3 L21,21 L3,21 Z M3,17 L9,11 L14,16 L18,12 L21,15 M7,7 L8,7",
   "Fondo animado"=>"M9,1 L11,7 L17,9 L11,11 L9,17 L7,11 L1,9 L7,7 Z M19,14 L20,18 L24,19 L20,20 L19,24 L18,20 L14,19 L18,18 Z",
   "Orbe"=>"M12,1 A11,11 0 1 1 11.99,1 M1,12 L23,12 M3,6 L21,6 M3,18 L21,18 M12,1 C4,7 4,17 12,23 M12,1 C20,7 20,17 12,23 M12,1 L12,23",
   "Espectro"=>"M2,13 L6,13 L6,22 L2,22 Z M10,7 L14,7 L14,22 L10,22 Z M18,2 L22,2 L22,22 L18,22 Z",
   "Conexiones de terceros"=>"M4,12 L8,8 L12,8 L16,12 L12,16 L8,16 Z M12,12 L16,8 L20,8 L24,12 L20,16 L16,16 Z",
   "Tarjeta"=>"M10,18 L10,3 L20,1 L20,7 L10,9 M10,18 C7,15 2,18 3,21 C5,25 10,22 10,18",
   "Reloj"=>"M12,1 A11,11 0 1 1 11.99,1 M12,4 L12,12 L6,12",
   "Estadísticas técnicas"=>"M3,22 L3,14 M9,22 L9,8 M15,22 L15,11 M21,22 L21,3",
   "Rendimiento"=>"M12,1 A11,11 0 1 1 11.99,1 M12,12 L18,6 M5,7 L7,8 M5,16 L7,15 M17,17 L19,18 M11,4 L11,6",
   _=>"M12,1 L12,12 M6,4 A10,10 0 1 0 18,4"
  };
  var path=(Microsoft.UI.Xaml.Shapes.Path)XamlReader.Load("<Path xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' Stroke='#1598FF' StrokeThickness='1.6' StrokeStartLineCap='Round' StrokeEndLineCap='Round' Data='"+data+"'/>");
  var row=new StackPanel{Orientation=Orientation.Horizontal,Spacing=14};row.Children.Add(new Viewbox{Width=20,Height=20,Child=path});row.Children.Add(new TextBlock{Text=L10n.Text(name),FontSize=15,VerticalAlignment=VerticalAlignment.Center});return row;
 }
 JsonObject CurrentSettings=>state["independent"]?.GetValue<bool>()==true&&state["displays"]?[profile] is JsonObject display?display:state["global"]?.AsObject()??new();
 JsonNode? Value(string key)=>CurrentSettings["values"]?[key];
 async Task<JsonObject> Request(JsonObject request){
  if(pipe.Length==0)throw new InvalidOperationException("Abre Ajustes desde WirePulse para conectar con el fondo.");await connection.WaitAsync();
  try{using var timeout=new CancellationTokenSource(request["op"]?.GetValue<string>() is "import" or "layout-import" or "layout-export" or "layout-capture"?TimeSpan.FromMinutes(10):TimeSpan.FromSeconds(8));await using var client=new NamedPipeClientStream(".",pipe,PipeDirection.InOut,PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly);await client.ConnectAsync(timeout.Token);using var writer=new StreamWriter(client,new UTF8Encoding(false),leaveOpen:true){AutoFlush=true};using var reader=new StreamReader(client,Encoding.UTF8,leaveOpen:true);await writer.WriteLineAsync(request.ToJsonString());var response=JsonNode.Parse(await reader.ReadLineAsync(timeout.Token)??"{}")!.AsObject();if(response["error"] is{} error)throw new InvalidOperationException(error.GetValue<string>());return response;}finally{connection.Release();}
 }
 JsonObject Command(string op,string? key=null,JsonNode? value=null,bool global=false)=>new(){["op"]=op,["key"]=key,["value"]=value,["profile"]=profile,["global"]=global};
 async Task FlushSliders(){var batch=pending.Values.ToArray();pending.Clear();foreach(var request in batch)await Apply(request);}
 async Task Apply(JsonObject request){try{state=await Request(request);UpdateLive();if(request["op"]?.GetValue<string>() is "startup" or "startup-priority")BuildPage();}catch(Exception ex){Error(ex.Message);}}
 async Task PickAvatar(string extension){
  try{
   var picker=new FileOpenPicker();
   InitializeWithWindow.Initialize(picker,WindowNative.GetWindowHandle(this));
   picker.FileTypeFilter.Add(extension);
   var file=await picker.PickSingleFileAsync();
   if(file==null)return;
   if(extension==".ffsd"&&state["avatarData"]?.ToString()!="Datos añadidos y verificados"){
    await new ContentDialog{XamlRoot=Content.XamlRoot,Title="Faltan los datos Mii",Content="Primero importa FFLResHigh.dat. WirePulse no distribuye estos datos. Debes obtenerlos por tu cuenta en Internet de una fuente autorizada. Mii es una marca de Nintendo. WirePulse no está afiliado a Nintendo.",CloseButtonText="Entendido"}.ShowAsync();return;
   }
   await Apply(Command("avatar-select",value:JsonValue.Create(file.Path)));
   BuildPage();
  }catch(Exception e){Error(e.Message);}
 }
 void AvatarControls(){
  var panel=Section("Avatares 3D");
  Toggle(panel,"Activar avatares",state["avatarEnabled"]?.GetValue<bool>()==true,v=>_=Apply(Command("avatar-enable",value:JsonValue.Create(v))));
  foreach(var (label,ext,key) in new[]{("Añadir modelo 3D (.glb)",".glb","avatarBody"),("Añadir datos Mii (.dat)",".dat","avatarData"),("Añadir personaje Mii (.ffsd)",".ffsd","avatarMii")}){
   var line=new StackPanel{Spacing=4};
   var buttons=new StackPanel{Spacing=8,Orientation=Orientation.Horizontal};
   buttons.Children.Add(Button(label,()=>_=PickAvatar(ext)));
   var clear=Button("Deseleccionar",async ()=>{
    try{await Apply(Command("avatar-clear",value:JsonValue.Create(ext)));BuildPage();}
    catch(Exception e){Error(e.Message);}
   });
   clear.IsEnabled=!string.IsNullOrEmpty(state[key]?.GetValue<string>());
   buttons.Children.Add(clear);line.Children.Add(buttons);
   if(clear.IsEnabled)line.Children.Add(new TextBlock{Text=L10n.Text(state[key]!.GetValue<string>()),Opacity=.8,TextWrapping=TextWrapping.Wrap});
   Row(panel,line);
  }
  Row(panel,new TextBlock{Text=L10n.Text("Elige DAT y FFSD para usar tu Mii de cuerpo completo, o selecciona un GLB. Mii es una marca de Nintendo. WirePulse no está afiliado a Nintendo."),TextWrapping=TextWrapping.Wrap});
 }
 async Task TransferLayout(bool import){try{await sliderWrites;await FlushSliders();if(import){var picker=new FileOpenPicker();InitializeWithWindow.Initialize(picker,WindowNative.GetWindowHandle(this));picker.FileTypeFilter.Add(".wirepulse");picker.FileTypeFilter.Add(".zip");var file=await picker.PickSingleFileAsync();if(file!=null){
 var warning=new ContentDialog{XamlRoot=((FrameworkElement)Content).XamlRoot,Title="¿Confías en el origen del diseño?",Content="Puede incluir widgets con código. La integridad no identifica al autor. El diseño sustituirá el escritorio actual.",PrimaryButtonText="Importar",CloseButtonText="Cancelar",DefaultButton=ContentDialogButton.Close};
 var character=new CheckBox{Content="Usar el personaje Mii incluido (.ffsd)"};
 using(var zip=System.IO.Compression.ZipFile.OpenRead(file.Path)){
  if(zip.GetEntry("assets/character.ffsd")!=null)warning.Content=new StackPanel{Children={new TextBlock{Text=warning.Content.ToString(),TextWrapping=TextWrapping.Wrap},character}};
  var entry=zip.GetEntry("layout.json")??throw new InvalidDataException("Falta layout.json.");
  if(entry.Length>2097152)throw new InvalidDataException("Manifiesto excesivo.");
  using var input=entry.Open();
  var data=new byte[(int)entry.Length];input.ReadExactly(data);
  using var header=System.Text.Json.JsonDocument.Parse(data);
  if(header.RootElement.GetProperty("version").GetInt32()==1)warning.Content+=" Diseño de una versión anterior. Se adaptará sin modificar el original. Algunas propiedades pueden variar.";
 }
 if(await warning.ShowAsync()!=ContentDialogResult.Primary)return;
 var importRequest=Command("layout-import",value:JsonValue.Create(file.Path));importRequest["character"]=character.IsChecked==true;await Apply(importRequest);BuildPage();}}else await ExportDesign();}catch(Exception ex){Error(ex.Message);}}
 void Error(string text){message.Title=L10n.Text("No se pudo aplicar el cambio");message.Message=L10n.Text(text);message.Severity=InfoBarSeverity.Error;message.IsOpen=true;}
 async Task SetIndependent(bool value)
 {
  if(loading)return;
  SyncDisplays();
  var dialog=new ContentDialog{
   XamlRoot=((FrameworkElement)Content).XamlRoot,
   Title=L10n.Text("Diseño de las pantallas"),
   Content=L10n.Text(value?"Elige cómo iniciar las pantallas secundarias. Se guardará una copia de los diseños actuales.":"Usar el diseño de la pantalla seleccionada en todas las pantallas. Se guardará una copia de los diseños actuales."),
   PrimaryButtonText=L10n.Text(value?"Copiar diseño":"Usar diseño seleccionado"),
   SecondaryButtonText=value?L10n.Text("Empezar vacías"):"",
   CloseButtonText=L10n.Text("Cancelar"),
   DefaultButton=ContentDialogButton.Close
  };
  var result=await dialog.ShowAsync();
  if(result==ContentDialogResult.None)return;
  await Apply(Command("display-layout-mode",value:JsonValue.Create(value?(result==ContentDialogResult.Primary?"copy":"empty"):"merge")));
  SyncDisplays();BuildPage();
 }
 void SyncDisplays(){bool previous=loading;loading=true;independent.IsChecked=state["independent"]?.GetValue<bool>()==true;var names=state["displays"]?.AsObject().Select(x=>x.Key).ToArray()??[];displays.ItemsSource=names;displays.Visibility=names.Length>1?Visibility.Visible:Visibility.Collapsed;if(!names.Contains(profile))profile=names.FirstOrDefault()??"";displays.SelectedItem=profile;loading=previous;}
 static TextBlock Text(string text,bool secondary=false,bool localize=true)=>new(){Text=localize?L10n.Text(text):text,TextWrapping=TextWrapping.Wrap,FontSize=secondary?12:14,Foreground=Brush(secondary?"#A4A4A4":"#F0F0F0")};
 StackPanel Section(string? title=null){var rows=new StackPanel{Spacing=0};var wrap=new StackPanel{Spacing=10};if(!string.IsNullOrEmpty(title))wrap.Children.Add(new TextBlock{Text=L10n.Text(title),FontSize=15,FontWeight=Microsoft.UI.Text.FontWeights.SemiBold,Margin=new Thickness(HeadingInset,4,0,0)});wrap.Children.Add(new Border{Child=rows,Background=Brush("#252525"),BorderBrush=Brush("#303030"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(12)});content.Children.Add(wrap);return rows;}
 static void Row(StackPanel rows,UIElement child){if(rows.Children.Count>0)rows.Children.Add(new Border{Height=1,Background=Brush("#343434"),Margin=new Thickness(12,0,12,0)});rows.Children.Add(new Border{Padding=new Thickness(16,13,16,13),Child=child});}
 static Button Button(string label,Action action){var b=new Button{Content=L10n.Text(label)};b.Click+=(_,_)=>action();return b;}
 static void Toggle(StackPanel rows,string title,bool value,Action<bool> change){var toggle=new ToggleSwitch{Header=L10n.Text(title),IsOn=value,OnContent=L10n.Text("Activado"),OffContent=L10n.Text("Desactivado"),HorizontalAlignment=HorizontalAlignment.Stretch};toggle.Toggled+=(_,_)=>change(toggle.IsOn);Row(rows,toggle);}
 static Button SidebarButton(string label,string asset,Action action){
  var button=Button(label,action);
  AutomationProperties.SetName(button,L10n.Text(label));
  button.HorizontalAlignment=HorizontalAlignment.Stretch;
  button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
  var row=new Grid{ColumnSpacing=8};
  row.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
  row.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});
  if(asset=="legal")row.Children.Add(new FontIcon{Glyph="\uEA18",FontSize=16,VerticalAlignment=VerticalAlignment.Center});
  else {
  var source=new Uri(System.IO.Path.Combine(AppContext.BaseDirectory,"Assets",$"support-{asset}.png"));
  row.Children.Add(new Image{Width=16,Height=16,VerticalAlignment=VerticalAlignment.Center,Source=new Microsoft.UI.Xaml.Media.Imaging.BitmapImage(source)});
  }
  var caption=Text(label);
  Grid.SetColumn(caption,1);
  row.Children.Add(caption);
  button.Content=row;
  return button;
 }
 void PropertyToggle(StackPanel rows,string title,string key,bool value,bool global=false)=>Toggle(rows,title,value,v=>_=Apply(Command("property",key,JsonValue.Create(v),global)));
 void PropertyChoice(StackPanel rows,string title,string[] choices,string current,string key,bool global=false){var grid=new Grid{ColumnSpacing=16};grid.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});grid.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});var caption=Text(title);caption.VerticalAlignment=VerticalAlignment.Center;grid.Children.Add(caption);var picker=new ComboBox{ItemTemplate=LocalizedChoices.Template,ItemsSource=choices,SelectedItem=current,HorizontalAlignment=HorizontalAlignment.Stretch};Grid.SetColumn(picker,1);grid.Children.Add(picker);picker.SelectionChanged+=(_,_)=>{if(picker.SelectedItem is string value)_=Apply(Command("property",key,JsonValue.Create(value),global));};Row(rows,grid);}
 void Input(StackPanel rows,string title,string value,string key,bool secret=false){var stack=new StackPanel{Spacing=8};stack.Children.Add(Text(title));if(secret){var box=new PasswordBox{Password=value,PlaceholderText=L10n.Text("Token de Playback")};box.LostFocus+=(_,_)=>_=Apply(Command("property",key,JsonValue.Create(box.Password),true));stack.Children.Add(box);}else{var box=new TextBox{Text=value};box.LostFocus+=(_,_)=>_=Apply(Command("property",key,JsonValue.Create(box.Text),true));stack.Children.Add(box);}Row(rows,stack);}
 const string FullResetMessage = "Se borrarán los ajustes, los diseños de todas las pantallas y los archivos importados en WirePulse. La app se reiniciará con la configuración inicial.";
 async Task Reset(string? category,bool complete=false)
 {
  string title=complete?"¿Restablecer WirePulse por completo?":category==null?"Restablecer todos los ajustes":"Restablecer ajustes";
  string description=complete?FullResetMessage:category==null?"Se restablecerán todos los ajustes. Los diseños y archivos se conservan.":"Se restablecerán los ajustes de esta página.";
  var dialog=new ContentDialog{XamlRoot=((FrameworkElement)Content).XamlRoot,Title=L10n.Text(title),Content=L10n.Text(description),PrimaryButtonText=L10n.Text(complete?"Restablecimiento completo":"Restablecer"),CloseButtonText=L10n.Text("Cancelar"),DefaultButton=ContentDialogButton.Close};
  if(await dialog.ShowAsync()!=ContentDialogResult.Primary)return;
  await sliderWrites;
  await FlushSliders();
  var request=Command(complete?"reset-complete":"reset-preferences");
  request["category"]=category;
  await Apply(request);
  if(!complete)BuildPage();
 }
 void BuildPage(bool navigating=false){
  if(loading)return;
  bool hasScene=CurrentSettings["scene"]?.GetValue<bool>()==true;
  bool Empty(string name)=>hasScene&&name is "Fondo animado" or "Orbe" or "Espectro" or "Reloj";
  foreach(var item in navigation.MenuItems.OfType<NavigationViewItem>())item.Visibility=Empty((string)item.Tag)?Visibility.Collapsed:Visibility.Visible;
  if(Empty(group)){navigation.SelectedItem=navigation.MenuItems[0];return;}
  if(navigating||pageHost.Content==null)content=new StackPanel{Spacing=22};
  else content.Children.Clear();
  heading.Text=L10n.Text(group);
  if(heading.Parent is Panel oldPage)oldPage.Children.Remove(heading);
  content.Children.Add(heading);
  if(navigating||pageHost.Content==null)pageHost.Content=new ScrollViewer{Content=content,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Padding=new Thickness(28,4,28,28)};
  updateStatus=audioStatus=fftStatus=analysisText=tempo=performance=mediaStatus=null;audioButton=null;

  if(group=="Audio")Audio();
  if(group=="Inicio"){var welcome=Section("Bienvenida");Row(welcome,Button("Guía de personalización",()=>_=Apply(Command("tutorial-guide"))));Row(welcome,Button("¿Qué hay de nuevo?",()=>_=Apply(Command("show-news"))));Toggle(welcome,"Mostrar la splash en cada inicio",state["showSplash"]?.GetValue<bool>()??false,v=>_=Apply(Command("show-splash",value:JsonValue.Create(v))));var updates=Section("Actualizaciones");Toggle(updates,"Comprobar al iniciar",state["updates"]?["automatic"]?.GetValue<bool>()??true,v=>_=Apply(Command("update-automatic",value:JsonValue.Create(v))));Row(updates,Text("Canal de actualizaciones"));var channel=new ComboBox{ItemsSource=new[]{"Estable","Beta (prereleases)"},ItemTemplate=LocalizedChoices.Template,SelectedIndex=state["updates"]?["channel"]?.GetValue<string>()=="beta"?1:0,HorizontalAlignment=HorizontalAlignment.Stretch};channel.SelectionChanged+=(_,_)=>_=Apply(Command("update-channel",value:JsonValue.Create(channel.SelectedIndex==1?"beta":"stable")));Row(updates,channel);Row(updates,Button("Comprobar ahora",()=>_=Apply(Command("update-check"))));updateStatus=Text(state["updates"]?["status"]?.GetValue<string>()??"",true);Row(updates,updateStatus);var rows=Section("Inicio de sesión");Row(rows,Text("Idioma"));var language=new ComboBox{ItemsSource=new[]{"Idioma del sistema","Español","Inglés"},ItemTemplate=LocalizedChoices.Template,SelectedIndex=Array.IndexOf(new[]{"system","es","en"},L10n.Preference),HorizontalAlignment=HorizontalAlignment.Stretch};language.SelectionChanged+=(_,_)=>{if(language.SelectedIndex>=0)L10n.SetPreference(new[]{"system","es","en"}[language.SelectedIndex]);};Row(rows,language);Row(rows,Text("Reinicia WirePulse para aplicar el idioma.",true));Toggle(rows,"Abrir WirePulse al iniciar sesión",state["startup"]?.GetValue<bool>()==true,v=>_=Apply(Command("startup",value:JsonValue.Create(v))));Row(rows,Text("Se aplica a tu cuenta y a todas las pantallas. Al iniciar sesión el fondo se abre sin mostrar los ajustes.",true));Toggle(rows,"Inicio prioritario",state["startupPriority"]?.GetValue<bool>()==true,v=>_=Apply(Command("startup-priority",value:JsonValue.Create(v))));Row(rows,Text("Activarlo habilita el inicio automático mediante una tarea al iniciar sesión, sin retraso configurado. Windows decide el orden final. No cambia la prioridad de CPU.",true));Row(rows,Button("Gestionar aplicaciones de inicio",()=>OpenUri("ms-settings:startupapps")));}

  if(group=="Conexiones de terceros"){AvatarControls();ObsControls();BluetoothControls();var rows=Section("Cider");Input(rows,"Dirección local de Cider",state["ciderUrl"]?.GetValue<string>()??"","CiderUrl");Input(rows,"Token de la API de Cider",state["ciderToken"]?.GetValue<string>()??"","CiderToken",true);Row(rows,Text("Cider es una aplicación de terceros. WirePulse no está afiliado a Cider ni a Apple.",true));Row(rows,Text("En Cider, abre Connectivity, activa la API local y crea un token con permisos Playback y Lyrics. Pégalo en WirePulse → Conexiones de terceros.",true));mediaStatus=Text("",true);Row(rows,mediaStatus);var spotify=Section("LRCLIB");Input(spotify,"ID público de LRCLIB (opcional)",state["lrclibAppId"]?.GetValue<string>()??"","LrclibAppId");Row(spotify,Text("LRCLIB funciona sin clave. Si quieres un ID opcional, crea una aplicación de cliente en lrclib.net/developers y pega su ID público aquí.",true));}
  bool scene=CurrentSettings["scene"]?.GetValue<bool>()==true;
  if(group=="Fondo animado"&&!scene){var rows=Section("Material");PropertyChoice(rows,"Tipo",["Estrellas","Malla","Neko Rain","Aurora"],CurrentSettings["backgroundStyle"]?.GetValue<string>()??"Estrellas","BackgroundStyle");tempo=Text("",true);Row(rows,tempo);Row(rows,Text("Sin sonido mantiene la velocidad base. Los beats aceleran el desplazamiento; los BPM se estiman a partir del audio.",true));}
  if(group=="Reloj"&&!scene){var rows=Section("Fuente");using var fonts=Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Fonts");string[] names=new[]{"System","Segoe UI","Arial","Consolas"}.Concat(fonts?.GetValueNames().Select(s=>s.Replace(" (TrueType)","").Replace(" (OpenType)",""))??[]).Distinct().Order().ToArray();PropertyChoice(rows,"Fuente del reloj",names,CurrentSettings["clockFont"]?.GetValue<string>()??"System","ClockFont");}
  var specs=state["specs"]?.AsArray().OfType<JsonObject>().Where(s=>s["group"]?.GetValue<string>()==group&&!LayoutKeys.Contains(s["key"]!.GetValue<string>())&&(!scene||group is "Audio" or "Fondo" or "Rendimiento")).ToArray()??[];
  if(specs.Length>0){var rows=Section(group);foreach(var spec in specs)Control(rows,spec);}
  if(scene&&group is "Orbe" or "Espectro" or "Tarjeta" or "Reloj" or "Fondo animado"){var rows=Section("Objetos del escritorio");Row(rows,Text("El diseño contiene objetos independientes. Selecciona un objeto en Editar escritorio para ajustar sus propiedades.",true));}
  if(group=="Rendimiento")Performance();
  if(group=="Estadísticas técnicas")TechnicalStatistics();
  if(group=="Zona de peligro"){
   var preferences=Section("Ajustes");
   Row(preferences,Text("Se restablecerán todos los ajustes. Los diseños y archivos se conservan.",true));
   Row(preferences,Button("Restablecer todos los ajustes",()=>_=Reset(null)));
   var danger=Section("Elimina los datos de WirePulse");
   Row(danger,Text(FullResetMessage,true));
   var destructive=Button("Restablecimiento completo",()=>_=Reset(null,true));
   destructive.Background=Brush("#AA2535");
   destructive.Foreground=Brush("#FFFFFF");
   destructive.Resources["ButtonBackgroundPointerOver"]=Brush("#C63043");
   destructive.Resources["ButtonBackgroundPressed"]=Brush("#8E1D2A");
   Row(danger,destructive);
  }else content.Children.Add(Button("Restablecer ajustes",()=>_=Reset(group)));
  if(group=="Inicio"){
   var support=Section("Apoyo");
   var list=new StackPanel{Spacing=5};
   void ShowSupporters(JsonArray? names){
    list.Children.Clear();
    if(names is {Count:>0}){
     foreach(var name in names)list.Children.Add(Text(name?.GetValue<string>()??"",localize:false));
    }else list.Children.Add(Text("Aún no hay agradecimientos públicos.",true));
   }
   ShowSupporters(state["supporters"]?.AsArray());
   var credits=new Expander{Header=L10n.Text("Quiénes han apoyado en Ko-fi"),Content=list};
   credits.Expanding+=async (_,_)=>{
    try{ShowSupporters((await Request(Command("refresh-supporters")))["supporters"]?.AsArray());}
    catch(Exception ex){System.Diagnostics.Trace.WriteLine(ex);}
   };
   Row(support,credits);
  }
  UpdateLive();
 }
 void Audio(){var rows=Section("Audio del sistema");Toggle(rows,"Priorizar los BPM de Cider cuando estén disponibles",state["useCiderBpm"]?.GetValue<bool>()==true,v=>_=Apply(Command("property","UseCiderBpm",JsonValue.Create(v),true)));Toggle(rows,"Estimar BPM con Centurion",state["estimateBpm"]?.GetValue<bool>()!=false,v=>_=Apply(Command("property","EstimateBpm",JsonValue.Create(v),true)));
 Toggle(rows,"El avatar y los fondos reaccionan a lo que ves",state["smartReactions"]?.GetValue<bool>()!=false,v=>_=Apply(Command("property","SmartReactions",JsonValue.Create(v),true)));
 Toggle(rows,"Detectar golpes solo en los graves",state["bassPulses"]?.GetValue<bool>()==true,v=>_=Apply(Command("property","BassPulses",JsonValue.Create(v),true)));
 Toggle(rows,"Usar BPM en destellos y otros efectos",state["tempoPulses"]?.GetValue<bool>()==true,v=>_=Apply(Command("property","TempoPulses",JsonValue.Create(v),true)));Row(rows,Text("Elige el ritmo de cada fondo en el editor. Sin BPM fiables se usan los golpes del audio.",true));
 Toggle(rows,"Centrar la escucha en la app de música",state["focusMusicAudio"]?.GetValue<bool>()==true,v=>_=Apply(Command("property","FocusMusicAudio",JsonValue.Create(v),true)));audioStatus=Text("");fftStatus=Text("",true);tempo=Text("",true);Row(rows,audioStatus);Row(rows,fftStatus);Row(rows,tempo);analysisText=Text("",true);Row(rows,analysisText);Row(rows,Text("Analiza el sonido que reproducen las aplicaciones, en memoria. No usa el micrófono ni guarda grabaciones.",true));var actions=new StackPanel{Orientation=Orientation.Horizontal,Spacing=10};audioButton=Button("Detener captura",()=>_=Apply(Command("audio")));actions.Children.Add(audioButton);actions.Children.Add(Button("Ajustes de audio",()=>OpenUri("ms-settings:sound")));Row(rows,actions);var meter=new Grid{Height=54,ColumnSpacing=2};AutomationProperties.SetName(meter,"Nivel del audio capturado");for(int i=0;i<64;i++){meter.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});meters[i]=new Rectangle{Fill=Brush("#1598FF"),Height=54,VerticalAlignment=VerticalAlignment.Bottom,RenderTransformOrigin=new Windows.Foundation.Point(.5,1),RenderTransform=new ScaleTransform{ScaleY=2.0/54}};Grid.SetColumn(meters[i],i);meter.Children.Add(meters[i]);}meter.Loaded+=(_,_)=>{CompositionTarget.Rendering-=RenderMeters;CompositionTarget.Rendering+=RenderMeters;};meter.Unloaded+=(_,_)=>{if(ReferenceEquals(activeMeter,meter)){CompositionTarget.Rendering-=RenderMeters;activeMeter=null;}};activeMeter=meter;Row(rows,meter);}
 void Control(StackPanel rows,JsonObject spec){string key=spec["key"]!.GetValue<string>(),title=spec["title"]!.GetValue<string>(),kind=spec["kind"]!.GetValue<string>();var value=Value(key);
  if(kind is "bool" or "toggle"){bool on=value is JsonValue v&&(v.TryGetValue<bool>(out var b)?b:v.TryGetValue<double>(out var d)&&d>.5);Toggle(rows,title,on,b=>_=Apply(Command("set",key,JsonValue.Create(b))));}
  else if(kind=="slider"){double step=spec["step"]!.GetValue<double>();var stack=new StackPanel{Spacing=6};var header=new Grid();header.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});header.ColumnDefinitions.Add(new(){Width=GridLength.Auto});header.Children.Add(Text(title));var number=Text(Format(value?.GetValue<double>()??0,step),true);Grid.SetColumn(number,1);header.Children.Add(number);stack.Children.Add(header);var slider=new WheelSafeSlider{Minimum=spec["min"]!.GetValue<double>(),Maximum=spec["max"]!.GetValue<double>(),StepFrequency=step,Value=value?.GetValue<double>()??0};slider.Resources["SliderTrackValueFill"]=Brush("#007AFF");slider.Resources["SliderThumbBackground"]=Brush("#007AFF");AutomationProperties.SetName(slider,L10n.Text(title));slider.ValueChanged+=(_,_)=>{number.Text=Format(slider.Value,step);pending[profile+"/"+key]=Command("set",key,JsonValue.Create(slider.Value));};stack.Children.Add(slider);Row(rows,stack);}
  else if(kind=="color"){var actions=new Grid();actions.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});actions.ColumnDefinitions.Add(new(){Width=GridLength.Auto});actions.Children.Add(Text(title));var colorButton=Button(value?.GetValue<string>()??"#FFFFFF",async()=>{var picker=new ColorPicker{IsAlphaEnabled=false,IsMoreButtonVisible=false};try{picker.Color=ParseColor(value?.GetValue<string>()??"#FFFFFF");}catch{}var dialog=new ContentDialog{Title=L10n.Text(title),Content=picker,PrimaryButtonText=L10n.Text("Aplicar"),CloseButtonText=L10n.Text("Cancelar"),XamlRoot=((FrameworkElement)Content).XamlRoot};if(await dialog.ShowAsync()==ContentDialogResult.Primary){var c=picker.Color;await Apply(Command("set",key,JsonValue.Create($"#{c.R:X2}{c.G:X2}{c.B:X2}")));BuildPage();}});Grid.SetColumn(colorButton,1);actions.Children.Add(colorButton);Row(rows,actions);Row(rows,GradientControls.Create(CurrentSettings["gradients"]?[key]?.AsObject(),()=>((FrameworkElement)Content).XamlRoot,(g,gesture)=>{_=Apply(Command("gradient",key,g));},Error,value?.GetValue<string>()??"#ffffff",gradientState:on=>actions.Visibility=on?Visibility.Collapsed:Visibility.Visible));}

 }
 TextBlock? statusFace,statusTitle,statusReason,statusAudio,statusResources,statusRecommendation;
 CompositeTransform statusMotion=new();
 Storyboard? faceAnimation;
 long nextFaceMotion;
 bool blinkInstead;
 string currentHealth="";
 void TechnicalStatistics(){
  currentHealth="";nextFaceMotion=0;blinkInstead=false;
  faceAnimation?.Stop();statusMotion=new CompositeTransform();
  var overview=new StackPanel{Spacing=8};
  var hero=new StackPanel{Orientation=Orientation.Horizontal,Spacing=16};
  statusFace=new TextBlock{FontFamily=new FontFamily("Segoe UI Emoji"),FontSize=46,MinWidth=64,RenderTransform=statusMotion,RenderTransformOrigin=new Windows.Foundation.Point(.5,.5)};
  var title=new StackPanel{Spacing=3};
  statusTitle=Text("");statusTitle.FontSize=22;
  statusReason=Text("",true);
  title.Children.Add(statusTitle);title.Children.Add(statusReason);
  hero.Children.Add(statusFace);hero.Children.Add(title);
  overview.Children.Add(hero);
  statusAudio=Text("",true);statusResources=Text("",true);
  overview.Children.Add(statusAudio);overview.Children.Add(statusResources);

  content.Children.Add(overview);
  var explanation=Text("La fluidez se valora a partir del dibujo sostenido. El objetivo indica cuánto se aprovecha la frecuencia configurada.",true);
  content.Children.Add(new Expander{Header=L10n.Text("Estados de rendimiento"),Content=explanation});
  statusRecommendation=Text("",true);
  var recommendation=Section("Recomendación");Row(recommendation,statusRecommendation);
  var rows=Section("Pantallas");
  performance=Text("",true);
  Row(rows,performance);
  Row(rows,Text("Los tiempos reflejan trabajo medido en CPU. FPS presentados y tiempo de GPU: no disponibles.",true));
  resourceDetails=Text("",true);
  Row(Section("Desglose de recursos"),resourceDetails);
  content.Children.Add(LiveLog());
 }
 TextBlock? resourceDetails;
 long resourceTime;
 double previousSettingsCpu;
 void UpdateResourceDetails(){
  var now=Environment.TickCount64;
  if(resourceDetails==null||now-resourceTime<1000&&resourceDetails.Text.Length>0)return;
  using var proc=Process.GetCurrentProcess();
  var seconds=proc.TotalProcessorTime.TotalSeconds;
  string ui=resourceTime==0?"…":$"{(seconds-previousSettingsCpu)*100000/(now-resourceTime)/Environment.ProcessorCount:F1}%";
  resourceTime=now;previousSettingsCpu=seconds;
  double N(string field)=>state[field]?.GetValue<double>()??0;
  string T(string key)=>L10n.Text(key);
  resourceDetails.Text=string.Join("\n",
   $"{T("Motor y audio")}   ·   CPU {N("cpuPercent"):F1}%   ·   RAM {N("workingSetMiB"):F1} MiB",
   $"{T("CPU de usuario")} {N("userCpuPercent"):F1}%   ·   {T("CPU del sistema")} {Math.Max(0,N("cpuPercent")-N("userCpuPercent")):F1}%",
   $"{T("Ajustes")}   ·   CPU {ui}   ·   RAM {proc.WorkingSet64/1048576d:F1} MiB",
   $"{T("Memoria administrada")} {N("managedMiB"):F1} MiB   ·   {T("Caché de GIF")} {N("cachedGifBytes")/1048576:F1} MiB",
   $"{T("Texturas estimadas")} {N("retainedImageTextureBudgetBytes")/1048576:F1} MiB",
   T("La memoria puede solaparse. No sumes las cifras."));
 }
 void UpdateHealth(){
  if(group!="Estadísticas técnicas"||statusTitle==null)return;
  var displays=state["performance"]?.AsArray().OfType<JsonObject>().ToArray()??[];
  int? rating=state["fluencyRating"]?.GetValue<int>();
  bool hasDrawing=displays.Any(d=>d["measuresDrawing"]?.GetValue<bool>()==true &&
   d["paused"]?.GetValue<bool>()!=true && string.IsNullOrEmpty(d["suspended"]?.GetValue<string>()));
  var paused=displays.Length>0&&displays.All(d=>d["paused"]?.GetValue<bool>()==true||
   d["suspended"]?.GetValue<string>() is "pantalla completa" or "ventana maximizada");
  var health=paused?("😴","En reposo","#9BBFFA","La animación está pausada.","Reanuda la animación para volver a medir."):
   displays.Length>0&&!hasDrawing?("😌","Sin dibujo continuo","#A4A4A4","No hay visualizadores activos con medición continua.","Los tiempos reflejan trabajo medido en CPU. FPS presentados y tiempo de GPU: no disponibles."):
   rating==null?("😌","Recopilando datos","#A4A4A4","Esperando mediciones de dibujo.","Espera a que comience el renderizado."):
   rating==4?("😁","Rendimiento excelente","#57DD75","Dibujo sostenido de alta fluidez.","No necesitas cambiar ningún ajuste."):
   rating==3?("😌","Rendimiento correcto","#79D686","Dibujo sostenido con buena fluidez.","Observa la cadencia si notas tirones."):
   rating==2?("😟","Rendimiento mejorable","#FFC466","La cadencia de dibujo puede mejorar.","Compara los FPS de actualización y dibujo."):
   rating==1?("😣","Rendimiento bajo","#FFA26E","La cadencia de dibujo es baja.","Revisa los objetos activos y el motor gráfico."):
   ("😞","Rendimiento crítico","#FF8989","La cadencia de dibujo es crítica o se ha detenido.","Revisa las pantallas y los intentos sin textura libre.");
  statusTitle.Text=L10n.Text(health.Item2);statusTitle.Foreground=Brush(health.Item3);
  statusReason!.Text=L10n.Text(health.Item4)+(state["fluencyVariable"]?.GetValue<bool>()==true ? " "+L10n.Text("La cadencia de dibujo ha variado en las últimas muestras.") : "");
  statusRecommendation!.Text=L10n.Text(health.Item5);
  statusAudio!.Text=L10n.Text("Procesamiento de audio")+" · "+(state["audio"]?.GetValue<string>()??"");
  statusResources!.Text=string.Format(L10n.Text("Consumo de recursos · CPU {0:0.0}% · RAM {1:0} MiB"),state["cpuPercent"]?.GetValue<double>()??0,state["workingSetMiB"]?.GetValue<double>()??0);
  UpdateResourceDetails();
  bool changed=currentHealth!=health.Item2;
  if(changed){
   currentHealth=health.Item2;statusFace!.Text=health.Item1;
   blinkInstead=false;nextFaceMotion=0;
  }
  long now=Environment.TickCount64;
  if(now<nextFaceMotion||statusFace?.IsLoaded!=true)return;
  nextFaceMotion=now+6500;
  if(!new Windows.UI.ViewManagement.UISettings().AnimationsEnabled)return;
  AnimateFace(health.Item1,blinkInstead);
  blinkInstead=!blinkInstead;
 }
 void AnimateFace(string emoji,bool blink){
  faceAnimation?.Stop();
  var (property,baseline,peak,mid)=blink||emoji=="😌"
   ? ("ScaleY",1d,.83d,1d)
   : emoji switch{
    "😁"=>("TranslateY",0d,-8d,2d),
    "😴"=>("Rotation",0d,9d,4d),
    "😟" or "😣"=>("Rotation",0d,-9d,7d),
    _=>("TranslateY",0d,5d,2d)
   };
  var motion=new DoubleAnimationUsingKeyFrames{EnableDependentAnimation=true};
  void Key(int ms,double value)=>motion.KeyFrames.Add(new EasingDoubleKeyFrame{
   KeyTime=KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(ms)),Value=value,
   EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseInOut}
  });
  Key(0,baseline);Key(140,peak);Key(280,mid);Key(420,baseline);
  Storyboard.SetTarget(motion,statusMotion);Storyboard.SetTargetProperty(motion,property);
  faceAnimation=new Storyboard();faceAnimation.Children.Add(motion);faceAnimation.Begin();
 }
 string DisplayStatistics(JsonObject display){
  double Number(string key)=>display[key]?.GetValue<double>()??0;
  string suspended=display["suspended"]?.GetValue<string>()??"";
  string cadence=L10n.Text("Refresco {0:0} Hz · Objetivo {1:0} FPS · Actualización {2:0} FPS · Dibujo {3:0} FPS");
  string costs=L10n.Text("CPU: actualización {0:0.00} ms · envío de dibujo {1:0.00} ms");
  string objects=L10n.Text("Objetos: {0:0} visibles de {1:0} · {2:0} fotos · {3:0} GIF · {4:0} vídeos · {5:0} widgets");
  var counts=display["objects"] as JsonObject;
  int Count(string key)=>counts?[key]?.GetValue<int>()??0;
  string native=L10n.Text("D3D11: {0:0} solicitudes · {1:0} ejecuciones · {2:0} sin textura libre");
  return string.Join("\n",new[]{
   display["name"]?.GetValue<string>()??"",
   string.Format(cadence,Number("refreshHz"),Number("target"),Number("scheduledFps"),Number("fps")),
   Number("target")>0 && display["measuresDrawing"]?.GetValue<bool>()==true && suspended.Length==0 && display["paused"]?.GetValue<bool>()!=true
    ?string.Format(L10n.Text("Aprovechamiento del objetivo: {0:0}%"),100*Number("fps")/Number("target")):"",
   counts!=null?string.Format(objects,Count("visible"),Count("total"),Count("stillImages"),Count("gifs"),Count("videos"),Count("widgets")):"",
   string.Format(costs,Number("updateCpuMs"),Number("drawMs")),
   Number("nativeRequests")>0?string.Format(native,Number("nativeRequests"),Number("nativeAttempts"),Number("nativeTextureMisses")):"",
   display["backend"]?.GetValue<string>()??"",
   suspended.Length>0?L10n.Text(suspended):""
  }.Where(line=>line.Length>0));
 }
 void Performance(){var rows=Section("Motor de Windows");PropertyChoice(rows,"Motor de visualizadores",["Skia","Direct3D 11 · lotes GPU","Direct2D · vectorial"],state["engine"]?.GetValue<string>()??"Skia","WindowsEngine",true);PropertyChoice(rows,"API de interfaz · Skia",["Automático","DirectX 11","Vulkan","OpenGL","CPU (compatibilidad)"],state["renderer"]?.GetValue<string>()??"Automático","WindowsRenderer",true);Row(rows,Button("Aplicar y reiniciar",()=>_=Apply(Command("restart"))));Row(rows,Text("El cambio de motor se aplica al reiniciar. Si una API no está disponible, se utiliza una alternativa compatible.",true));var rows2=Section("Rendimiento");PropertyChoice(rows2,"Perfil de rendimiento",["Automático","Calidad","Ligero"],CurrentSettings["profile"]?.GetValue<string>()??"Automático","RenderProfile");PropertyToggle(rows2,"Pausar con una ventana maximizada","SuspendMaximized",CurrentSettings["suspendMaximized"]?.GetValue<bool>()??true);PropertyToggle(rows2,"Pausar con una app a pantalla completa","SuspendFullscreen",CurrentSettings["suspendFullscreen"]?.GetValue<bool>()??true);Toggle(rows2,"Pausar la animación",state["paused"]?.GetValue<bool>()==true,v=>_=Apply(Command("pause",value:JsonValue.Create(v))));Row(rows2,Text("Automático ajusta el detalle del orbe. Ligero limita la malla, elimina el resplandor y usa hasta 60 FPS. La frecuencia máxima respeta la de cada pantalla.",true));}
 static Color ParseColor(string value){value=value.TrimStart('#');return Color.FromArgb(255,Convert.ToByte(value[..2],16),Convert.ToByte(value.Substring(2,2),16),Convert.ToByte(value.Substring(4,2),16));}
 static string Format(double value,double step)=>value.ToString(step<.01?"0.000":step<1?"0.00":"0",CultureInfo.CurrentCulture);
 static void OpenUri(string uri)=>Process.Start(new ProcessStartInfo(uri){UseShellExecute=true});
 Grid? activeMeter;
 SettingsMeterReader? meterReader;
 string? meterPath;

 void UpdateMeterReader(){
  string? path=state["meterPath"]?.GetValue<string>();
  if(path==meterPath)return;
  meterReader?.Dispose();
  meterReader=null;
  meterPath=path;
  if(string.IsNullOrEmpty(path))return;
  try{meterReader=new SettingsMeterReader(path);}
  catch(IOException){}
  catch(UnauthorizedAccessException){}
 }

 void RenderMeters(object? sender,object args){
  if(closed||group!="Audio"||meterReader==null||AppWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter{State:Microsoft.UI.Windowing.OverlappedPresenterState.Minimized})return;
  bool fresh=state["audioRunning"]?.GetValue<bool>()==true&&meterReader.Read();
  for(int i=0;i<64;i++)PaintMeter(i,meterReader.Bands[i],fresh);
 }

 void PaintMeter(int index,double value,bool fresh){
  var bar=meters[index];
  ((ScaleTransform)bar.RenderTransform).ScaleY=Math.Clamp(fresh?value*52:2,2,54)/54;
  bar.Opacity=fresh?.85:.2;
 }

 ComboBox? bluetoothDevices;
 TextBlock? bluetoothStatus;
 Button? bluetoothConnect,bluetoothDisconnect;
 (string Id,string Name)[] bluetoothList=[];
 void ObsControls()
 {
  var rows = Section("Salida para OBS");
  var current = state["obs"];
  Row(rows, Text("En OBS añade una fuente Spout2 y selecciona WirePulse.", true));
  if (current?["error"]?.GetValue<string>() is { Length: > 0 } error)
      Row(rows, Text(error, true));
  var displays = state["displays"]!.AsObject().Select(pair => pair.Key).ToArray();
  var heights = new[] { 0, 720, 1080, 1440, 2160 };
  var rates = new[] { 30, 60 };
  var monitor = new ComboBox { ItemsSource = displays,
      SelectedIndex = Math.Max(0, Array.IndexOf(displays, current?["monitor"]?.GetValue<string>())) };
  var resolution = new ComboBox { ItemsSource = new[] { L10n.Text("Original"), "720p", "1080p", "1440p", "4K" },
      SelectedIndex = Math.Max(0, Array.IndexOf(heights, current?["height"]?.GetValue<int>() ?? 1080)) };
  var fps = new ComboBox { ItemsSource = new[] { "30 FPS", "60 FPS" },
      SelectedIndex = current?["fps"]?.GetValue<int>() == 30 ? 0 : 1 };
  JsonObject RequestOutput(string action) => new()
  {
   ["op"] = "obs-output", ["action"] = action, ["monitor"] = monitor.SelectedItem as string ?? "",
   ["height"] = heights[Math.Max(0, resolution.SelectedIndex)], ["fps"] = rates[Math.Max(0, fps.SelectedIndex)]
  };
  Toggle(rows, "Activar salida para OBS", current?["enabled"]?.GetValue<bool>() == true,
      async enabled => { await Apply(RequestOutput(enabled ? "enable" : "disable")); BuildPage(); });
  Row(rows, Text("Monitor")); Row(rows, monitor);
  Row(rows, Text("Resolución")); Row(rows, resolution);
  Row(rows, Text("FPS")); Row(rows, fps);
  foreach (var choice in new[] { monitor, resolution, fps })
      choice.SelectionChanged += async (_, _) => await Apply(RequestOutput("configure"));
  var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
  buttons.Children.Add(Button("Iniciar emisión Spout2", async () => { await Apply(RequestOutput("open")); BuildPage(); }));
  buttons.Children.Add(Button("Detener emisión Spout2", async () => { await Apply(RequestOutput("close")); BuildPage(); }));
  Row(rows, buttons);
 }

 void BluetoothControls()
 {
  var rows=Section("Recepción de audio Bluetooth");
  Toggle(rows,"Activar recepción Bluetooth",state["bluetooth"]?["enabled"]?.GetValue<bool>()==true,
   value=>_=Apply(Command("bluetooth-enable",value:JsonValue.Create(value))));
  Row(rows,Text("Empareja el teléfono en los ajustes de Bluetooth del sistema y luego selecciónalo aquí.",true));
  bluetoothStatus=Text("",true);
  Row(rows,bluetoothStatus);
  bluetoothDevices=new ComboBox{HorizontalAlignment=HorizontalAlignment.Stretch,PlaceholderText=L10n.Text("Selecciona un teléfono Bluetooth")};
  bluetoothList=[];
  bluetoothDevices.SelectionChanged+=(_,_)=>UpdateBluetooth();
  Row(rows,bluetoothDevices);
  bluetoothConnect=Button("Conectar Bluetooth",()=>{
   int index=bluetoothDevices.SelectedIndex;
   if(index>=0 && index<bluetoothList.Length)_=Apply(Command("bluetooth-connect",value:JsonValue.Create(bluetoothList[index].Id)));
  });
  bluetoothDisconnect=Button("Desconectar Bluetooth",()=>_=Apply(Command("bluetooth-disconnect")));
  Row(rows,new StackPanel{Orientation=Orientation.Horizontal,Spacing=8,Children={bluetoothConnect,bluetoothDisconnect}});
 }
 void UpdateBluetooth()
 {
  if(group!="Conexiones de terceros"||bluetoothDevices==null||bluetoothStatus==null||bluetoothConnect==null||bluetoothDisconnect==null)return;
  var receiver=state["bluetooth"];
  var list=(receiver?["devices"]?.AsArray()??[]).Where(d=>d!=null)
   .Select(d=>(Id:d!["id"]!.GetValue<string>(),Name:d!["name"]!.GetValue<string>())).ToArray();
  string connected=receiver?["connectedId"]?.GetValue<string>()??"";
  if(!bluetoothList.SequenceEqual(list)){
   int index=bluetoothDevices.SelectedIndex;
   string selected=index>=0&&index<bluetoothList.Length?bluetoothList[index].Id:connected;
   bluetoothList=list;
   bluetoothDevices.ItemsSource=list.Select(d=>d.Name).ToArray();
   bluetoothDevices.SelectedIndex=Array.FindIndex(list,d=>d.Id==selected);
  }
  string error=receiver?["error"]?.GetValue<string>()??"";
  bluetoothStatus.Text=error.Length>0?error:receiver?["status"]?.GetValue<string>()??"";
  bluetoothConnect.IsEnabled=bluetoothDevices.SelectedIndex>=0&&receiver?["enabled"]?.GetValue<bool>()==true;
  bluetoothDisconnect.IsEnabled=connected.Length>0;
 }
 void UpdateLive(){UpdateBluetooth();if(updateStatus!=null)updateStatus.Text=L10n.Text(state["updates"]?["status"]?.GetValue<string>()??"");if(audioStatus!=null)audioStatus.Text=L10n.Text(state["audio"]?.GetValue<string>()??"Conectando audio");int rate=state["sampleRate"]?.GetValue<int>()??0,fft=state["fft"]?.GetValue<int>()??0;if(fftStatus!=null)fftStatus.Text=L10n.Text($"64 bandas · FFT {fft} · {(fft>0?rate/(double)fft:0):0.00} Hz/bin · análisis 0–{rate/2:N0} Hz");if(audioButton!=null)audioButton.Content=L10n.Text(state["audioRunning"]?.GetValue<bool>()==true?"Detener captura":"Activar audio del sistema");var bands=state["bands"]?.AsArray();bool fresh=(state["age"]?.GetValue<double>()??99)<.4&&state["audioRunning"]?.GetValue<bool>()==true;UpdateMeterReader();if(audioStatus!=null&&meterReader==null)for(int i=0;i<64;i++)PaintMeter(i,bands!=null&&i<bands.Count?bands[i]?.GetValue<double>()??0:0,fresh);if(analysisText!=null)analysisText.Text=state["analysis"]?.GetValue<string>()??"";
  if(tempo!=null){double bpm=state["bpm"]?.GetValue<double>()??0;tempo.Text=bpm>0?((state["ciderTempo"]?.GetValue<double>()??0)>0?$"{bpm:0.#} BPM · Cider":$"{L10n.Text("BPM estimados")}   {bpm:0.#} · {L10n.Text("Confianza del ritmo")} {(state["confidence"]?.GetValue<double>()??0):P0}"):L10n.Text(state["estimateBpm"]?.GetValue<bool>()==false?"Estimación de BPM desactivada":"Esperando un ritmo estable");}if(mediaStatus!=null)mediaStatus.Text=L10n.Text(state["media"]?.GetValue<string>()??"");UpdateHealth();if(performance!=null)performance.Text=string.Join("\n",state["performance"]?.AsArray().OfType<JsonObject>().Select(DisplayStatistics)??[])+
   "\n"+string.Format(L10n.Text("Caché del proceso: {0:0.0} MiB de fotogramas GIF · {1:0.0} MiB estimados en texturas de imágenes"),
     (state["cachedGifBytes"]?.GetValue<double>()??0)/1048576,
     (state["retainedImageTextureBudgetBytes"]?.GetValue<double>()??0)/1048576);}
}
