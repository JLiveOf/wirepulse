using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using System.Text.Json;
using System.Diagnostics;
using System.Text.Json.Nodes;
namespace WirePulse;

public sealed partial class EditorWindow:Window {
 readonly Settings original,draft;readonly WallpaperView preview;readonly EditorCanvas canvas;readonly ListBox objects=new(){MinHeight=120,MaxHeight=230};readonly StackPanel properties=new(){Spacing=10};readonly Border inspector;readonly Stack<string> undo=[],redo=[];string initial;string? dragBefore;bool updating,finished;string? layerDrag;Border? dropIndicator;bool previewActive=true;readonly FramePacer previewPacer=new();double previewHz,lastHzRead;PixelRect previewScreen;
 readonly EditorViewport historyViewport;
 SceneDocument? timelineDraft;
 readonly SceneDocument initialScene;
 readonly string? initialImage;
 internal Settings PreviewSettings=>draft;
 SceneDocument Document=>draft.Scene!;SceneItem? Selected=>Document.Items.FirstOrDefault(x=>x.Id==canvas.SelectedId);
 public EditorWindow(Settings settings,Spectrum spectrum,MediaService media,PixelRect screen,double scaling,string display,string? selected=null,bool tutorial=false,bool clean=false,WallpaperView? live=null){tutorialActive=tutorial;original=settings;previewScreen=screen;draft=settings.Preview();var viewport=new Size(screen.Width/scaling,screen.Height/scaling);if(tutorial){
    draft.Scene=SceneDocument.StartingLayout(clean);
    draft.Values["backgroundimage"]=JsonValue.Create("");
  }else draft.Scene??=SceneDocument.Migrate(settings,viewport);if(!Document.Items.Any(i=>i.IsBackground)&&Document.Items.Count<256){
    var backdrop=SceneDocument.New("background",viewport,draft);
    backdrop.Visible=false;
    Document.Items.Insert(0,backdrop);
  }
  initial=Snapshot();Title=L10n.Text("WirePulse · Editar escritorio · ")+display;WindowDecorations=WindowDecorations.None;ShowInTaskbar=false;Topmost=true;CanResize=false;Position=screen.Position;Width=viewport.Width;Height=viewport.Height;Background=Brushes.Black;
  windowsScreen=screen;windowsScaling=scaling;windowsOriginalSnapshot=JsonSerializer.Serialize(original.Scene);useWindowsEditor=OperatingSystem.IsWindows()?File.Exists(Path.Combine(AppContext.BaseDirectory,"WindowsSettings","WirePulse.Settings.exe")):OperatingSystem.IsLinux()&&LinuxSettingsHost.Available;Topmost=OperatingSystem.IsWindows();
  initialScene=clean||tutorial?LayoutPackage.Create(original,viewport).Scene:Document.Clone();
  initialImage=tutorial?null:TimePulse.Thumbnail(live);
  preview=new WallpaperView(draft,spectrum,media,editorOverflow:true,live:tutorial||clean?null:live);
  Closing+=(_,e)=>{if(!e.Cancel)preview.ReturnScene();};canvas=new EditorCanvas(()=>Document){Snapping=settings.EditorSnap,SelectedId=selected??draft.Scene.Items.FirstOrDefault(i=>i.Kind=="card"&&i.Visible)?.Id};var root=new Grid();var editorViewport=new EditorViewport(preview,canvas,()=>UsesMesh(Document));historyViewport=editorViewport;root.Children.Add(editorViewport);
  if(OperatingSystem.IsWindows())root.Children.Add(CreateEditorInstructions(viewport.Width));
  var panel=new DockPanel{Margin=new Thickness(16)};var heading=new StackPanel{Spacing=8};heading.Children.Add(new TextBlock{Text=L10n.Text("Objetos"),FontSize=20,FontWeight=FontWeight.Bold});heading.Children.Add(new TextBlock{Text=L10n.Text("Arrastra ⠿ para ordenar capas · arriba queda delante"),TextWrapping=TextWrapping.Wrap,Foreground=Brushes.LightGray});heading.Children.Add(objects);DockPanel.SetDock(heading,Dock.Top);panel.Children.Add(heading);if(OperatingSystem.IsWindows()){var footer=EditorFooter();DockPanel.SetDock(footer,Dock.Bottom);panel.Children.Add(footer);}panel.Children.Add(new ScrollViewer{Content=properties});inspector=new Border{Width=300,MaxHeight=Math.Max(200,viewport.Height-120),HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(16),Background=new SolidColorBrush(Color.Parse("#f21a202b")),BorderBrush=new SolidColorBrush(Color.Parse("#55667788")),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(14),Child=panel};root.Children.Add(inspector);
inspector.IsVisible=!useWindowsEditor;
  var bar=new WrapPanel{Orientation=Orientation.Horizontal,ItemSpacing=8,LineSpacing=8};var add=new Button{Content=L10n.Text("＋ Añadir")};var menu=new ContextMenu();foreach(var pair in AvailableKinds()){string kind=pair.Key;var item=new MenuItem{Header=L10n.Text(pair.Value),IsEnabled=CanAddInSession(kind)};item.Click+=async(_,_)=>await Add(kind);menu.Items.Add(item);}var widgetFolder=new MenuItem{Header=L10n.Text("Widget desde carpeta…"),IsEnabled=CanAddInSession("widget")};widgetFolder.Click+=async(_,_)=>{var folders=await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions{Title=L10n.Text("Carpeta del widget"),AllowMultiple=false});if(folders.Count>0)await Add("widget",folders[0].TryGetLocalPath());};menu.Items.Add(widgetFolder);add.Click+=(_,_)=>menu.Open(add);bar.Children.Add(add);
  Button(bar,"↶ Deshacer",()=>History(undo,redo));Button(bar,"↷ Rehacer",()=>History(redo,undo));var snap=new CheckBox{Content=L10n.Text("Magnetismo"),IsChecked=canvas.Snapping,VerticalAlignment=VerticalAlignment.Center};snap.IsCheckedChanged+=(_,_)=>{canvas.Snapping=snap.IsChecked==true;draft.EditorSnap=canvas.Snapping;};bar.Children.Add(snap);duplicateAction=Button(bar,"Duplicar",Duplicate);deleteAction=Button(bar,"Eliminar objeto",Delete);Button(bar,"Propiedades",()=>inspector.IsVisible=!inspector.IsVisible);Button(bar,"Cancelar",()=>Finish(false));var save=Button(bar,"Guardar diseño",()=>Finish(true));save.Background=new SolidColorBrush(Color.Parse("#26835a"));var dock=new Border{HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(18),Padding=new Thickness(12),CornerRadius=new CornerRadius(14),Background=new SolidColorBrush(Color.Parse("#f21a202b")),Child=bar};root.Children.Add(dock);
dock.IsVisible=!useWindowsEditor;
if(tutorial&&!useWindowsEditor){
  var hint=new TextBlock{TextWrapping=TextWrapping.Wrap,Width=286};
  var orbProperties=new Button{Content=L10n.Text("Ver propiedades del orbe"),IsVisible=false};
  orbProperties.Click+=(_,_)=>{if(TutorialOrb is {} orb){inspector.IsVisible=true;Select(orb.Id);}};
  void UpdateHint(){
   orbProperties.IsVisible=TutorialHasOrb;
   hint.Text=TutorialHasOrb?L10n.Text("En Propiedades, elige Original u Orbe con imagen. Prueba el color y el gradiente en Original, o elige una imagen y ajusta la opacidad. Con Canal de audio eliges si reacciona al lado izquierdo, al derecho o a ambos.")+"\n\n"+L10n.Text("Ctrl + arrastrar mueve el lienzo. Ctrl + rueda cambia el zoom. Haz doble clic en el orbe para que el marco se vuelva naranja y el zoom cambie su tamaño. Arrastra el punto para girarlo. El fondo se edita al final de Objetos. Pulsa «Guardar diseño»."):L10n.Text(TutorialAdd);
  }
  UpdateHint();
  var guide=new StackPanel{Spacing=8,Children={new TextBlock{Text=L10n.Text("Añade tu primer orbe"),FontSize=21,FontWeight=FontWeight.Bold},hint,orbProperties}};
  var card=new Border{Margin=new Thickness(18),Padding=new Thickness(16),CornerRadius=new CornerRadius(14),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,Background=new SolidColorBrush(Color.Parse("#f21a202b")),Child=guide};
  Button(guide,"Cerrar guía",()=>card.IsVisible=false);
  root.Children.Add(card);
  tutorialChanged=UpdateHint;
 }
Content=root;
  Opened+=(_,_)=>{WindowState=WindowState.FullScreen;editorViewport.EnterEditor();};
  objects.SelectionChanged+=(_,_)=>{if(updating)return;canvas.SelectedId=(objects.SelectedItem as SceneItem)?.Id;canvas.InvalidateVisual();Inspector();draft.Save();};canvas.SelectionChanged+=()=>{RefreshList();Inspector();draft.Save();};canvas.DragStarted+=()=>dragBefore=Snapshot();canvas.Changed+=()=>draft.Save();canvas.DragEnded+=()=>{if(dragBefore!=null&&dragBefore!=Snapshot()){undo.Push(dragBefore);redo.Clear();}dragBefore=null;Inspector();};KeyDown+=Keys;Closed+=(_,_)=>{previewActive=false;
foreach(var secondary in secondaryCanvases.Values)secondary.Close();
secondaryCanvases.Clear();
windowsPreviewActive=false;
preview.Dispose();};
ScheduleWindowsPreview();
RefreshList();Inspector();
 }
 readonly Dictionary<PixelRect,Window> secondaryCanvases=[];
 internal void SetSecondaryCanvases(IEnumerable<(PixelRect Bounds,double Scaling,string Name)> screens,Spectrum spectrum,MediaService media,Func<PixelRect,WallpaperView?>? live=null)
 {
  var desired=screens.ToDictionary(screen=>screen.Bounds);
  foreach(var bounds in secondaryCanvases.Keys.Where(bounds=>!desired.ContainsKey(bounds)).ToArray()){
   secondaryCanvases[bounds].Close();
   secondaryCanvases.Remove(bounds);
  }
  foreach(var (bounds,display) in desired){
   if(secondaryCanvases.ContainsKey(bounds))continue;
   var other=TransferPreview(display.Name);
   var previewConfig=other??draft;
   double scaling=display.Scaling;
   var mirror=new WallpaperView(previewConfig,spectrum,media,editorOverflow:true,live:live?.Invoke(bounds));
   var input=new EditorCanvas(()=>previewConfig.Scene!){SelectedId=other==null?canvas.SelectedId:null,Snapping=previewConfig.EditorSnap};
   var commands=new StackPanel{Orientation=Orientation.Horizontal,Spacing=8,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(10)};
   Button(commands,"↶ Deshacer",()=>History(undo,redo));
   Button(commands,"↷ Rehacer",()=>History(redo,undo));
   Button(commands,"Cancelar",()=>Finish(false));
   Button(commands,"Guardar diseño",()=>Finish(true));
   var root=new Grid();
   var editorViewport=new EditorViewport(mirror,input,()=>UsesMesh(previewConfig.Scene!));
   root.Children.Add(editorViewport);
   root.Children.Add(commands);
   var window=new Window{Title=Title,ShowInTaskbar=false,ShowActivated=false,Topmost=OperatingSystem.IsWindows(),CanResize=false,WindowDecorations=WindowDecorations.None,WindowStartupLocation=WindowStartupLocation.Manual,Position=bounds.Position,Width=bounds.Width/scaling,Height=bounds.Height/scaling,Background=Brushes.Black,Content=root};
   var pacer=new FramePacer();
   double refresh=DisplayTiming.RefreshRate(bounds);
   bool active=true;
   void Synchronize(){
    if(other==null){input.SelectedId=canvas.SelectedId;input.Snapping=canvas.Snapping;}
    input.InvalidateVisual();
   }
   void Frame(){
    if(!active)return;
    window.RequestAnimationFrame(_=>{
     if(!active)return;
     var now=Stopwatch.GetTimestamp()/(double)Stopwatch.Frequency;
     double target=draft.On("unlimitedfps")?refresh:Math.Min(refresh,Math.Clamp(draft.N("fps"),15,360));
     if(draft.RenderProfile=="Ligero")target=Math.Min(target,60);
     mirror.SetFrameLimit(target);
     if(pacer.Due(now,target))mirror.Advance(now);
     Frame();
    });
   }
   input.SelectionChanged+=()=>{if(other==null){canvas.SelectedId=input.SelectedId;canvas.InvalidateVisual();RefreshList();Inspector();}};
   input.DragStarted+=()=>dragBefore=Snapshot();
   input.Changed+=()=>{if(other==null)canvas.InvalidateVisual();previewConfig.Save();};
   input.DragEnded+=()=>{if(dragBefore is {} before&&before!=Snapshot()){undo.Push(before);redo.Clear();}dragBefore=null;Inspector();};
   input.PointerPressed+=(_,_)=>{input.Snapping=other?.EditorSnap??canvas.Snapping;};
   previewConfig.Changed+=Synchronize;
   if(other==null)window.KeyDown+=Keys;
   window.Opened+=(_,_)=>{window.WindowState=WindowState.FullScreen;editorViewport.EnterEditor(reserveInspector:false);Frame();};
   window.Closing+=(_,args)=>{if(active&&!finished&&!args.IsProgrammatic&&args.CloseReason==WindowCloseReason.WindowClosing){args.Cancel=true;Finish(false);}};
   window.Closing+=(_,e)=>{if(!e.Cancel)mirror.ReturnScene();};
   window.Closed+=(_,_)=>{active=false;previewConfig.Changed-=Synchronize;mirror.Dispose();};
   secondaryCanvases.Add(bounds,window);
   window.Show();
  }
 }
 static bool UsesMesh(SceneDocument scene)=>scene.Items.Any(item=>item.IsBackground&&item.Visible&&item.Opacity>0&&item.BackgroundMode=="mesh");
 internal bool InTutorial=>tutorialActive;
 public PixelRect EditingScreen=>previewScreen;
 void SchedulePreview(){RequestAnimationFrame(_=>{if(!previewActive)return;double now=Stopwatch.GetTimestamp()/(double)Stopwatch.Frequency;if(previewHz==0||now-lastHzRead>2){previewHz=DisplayTiming.RefreshRate(previewScreen);lastHzRead=now;}double target=draft.On("unlimitedfps")?previewHz:Math.Min(previewHz,Math.Clamp(draft.N("fps"),15,360));if(draft.RenderProfile=="Ligero")target=Math.Min(target,60);preview.SetFrameLimit(target);if(previewPacer.Due(now,target))preview.Advance(now);SchedulePreview();});}
 Slider Range(string label,double value,double min,double max,double step,Action<double> change){var row=new StackPanel{Spacing=4};var caption=new TextBlock{Text=L10n.Text(label)+" · "+value.ToString("0.##")};row.Children.Add(caption);var slider=new WheelSafeSlider{Minimum=min,Maximum=max,Value=Math.Clamp(value,min,max),SmallChange=step,TickFrequency=step,IsSnapToTickEnabled=true};bool gesture=false;slider.AddHandler(PointerPressedEvent,(_,_)=>{Checkpoint();gesture=true;},Avalonia.Interactivity.RoutingStrategies.Tunnel);slider.AddHandler(PointerReleasedEvent,(_,_)=>gesture=false,Avalonia.Interactivity.RoutingStrategies.Tunnel);slider.PointerCaptureLost+=(_,_)=>gesture=false;slider.PropertyChanged+=(_,e)=>{if(e.Property!=Slider.ValueProperty)return;if(!gesture)Checkpoint();change(slider.Value);caption.Text=L10n.Text(label)+" · "+slider.Value.ToString("0.##");Changed();};row.Children.Add(slider);properties.Children.Add(row);return slider;}
 public void Select(string id){canvas.SelectedId=id;RefreshList();Inspector();draft.Save();}
 static Button Button(Panel target,string label,Action action){var button=new Button{Content=L10n.Text(label)};button.Click+=(_,_)=>action();target.Children.Add(button);return button;}
 sealed record EditingSnapshot(SceneDocument Scene,Dictionary<string,SceneDocument> Destinations);
 string Snapshot()=>JsonSerializer.Serialize(new EditingSnapshot(Document,transferTargets.ToDictionary(p=>p.Key,p=>p.Value.Draft.Scene!)));
 void Checkpoint(){undo.Push(Snapshot());if(undo.Count>80){var keep=undo.Take(80).Reverse().ToArray();undo.Clear();foreach(var s in keep)undo.Push(s);}redo.Clear();}
 Dictionary<string,string> AvailableKinds(){
  var menu=SceneDocument.Names.Where(pair=>pair.Key!="background").ToDictionary(pair=>pair.Key,pair=>pair.Value);

  return menu;
 }
 readonly Dictionary<string,(Settings Profile,Settings Draft,SceneDocument Baseline)> transferTargets=[];
 internal void SetTransferTargets(IEnumerable<(string Name,Settings Profile,Size Size)> targets)
 {
  foreach(var (name,profile,size) in targets){
   var target=profile.Preview();
   target.Scene??=SceneDocument.Migrate(profile,size);
   transferTargets.Add(name,(profile,target,target.Scene.Clone()));
  }
  initial=Snapshot();
 }
 internal Settings? TransferPreview(string display)=>transferTargets.TryGetValue(display,out var target)?target.Draft:null;
 string[] TransferDisplays=>transferTargets.Keys.ToArray();
 void TransferToDisplay(SceneItem? item,string display,bool copy)
 {
  if(item is not {IsBackground:false,Locked:false}||!transferTargets.TryGetValue(display,out var target))return;
  var destination=target.Draft.Scene!;
  if(destination.Items.Count>=256)throw new InvalidOperationException(L10n.Text("El diseño admite como máximo 256 objetos"));
  var moved=item.Clone();
  if(copy||destination.Items.Any(other=>other.Id==moved.Id))moved.Id=Guid.NewGuid().ToString("N");
  Checkpoint();
  destination.Items.Add(moved);
  if(!copy){Document.Items.Remove(item);canvas.SelectedId=null;}
  target.Draft.Save();
  Changed(true);
  Inspector();
 }
 void PersistDesign()
 {
  foreach(var target in transferTargets.Values){
   if(JsonSerializer.Serialize(target.Draft.Scene)==JsonSerializer.Serialize(target.Baseline))continue;
   TimePulse.Record(target.Profile,target.Baseline,target.Draft.Scene!,null);
   target.Profile.Scene=target.Draft.Scene!.Clone();
   target.Profile.Save();
  }
  original.Scene=Document.Clone();
  original.Values["backgroundimage"]=JsonValue.Create("");
  original.EditorSnap=canvas.Snapping;
  original.Save();
  if(!tutorialActive)TimePulse.Record(original,initialScene,Document,initialImage);
  TutorialCompleted=TutorialHasOrb;
 }
 void Changed(bool list=false){tutorialChanged?.Invoke();if(Document.Items.Any(i=>i.IsBackground))Document.Items=Document.Items.OrderBy(i=>!i.IsBackground).ToList();draft.Save();canvas.InvalidateVisual();if(list)RefreshList();}
 void History(Stack<string> source,Stack<string> destination){if(source.Count==0)return;destination.Push(Snapshot());var state=JsonSerializer.Deserialize<EditingSnapshot>(source.Pop())!;draft.Scene=state.Scene;foreach(var (name,document) in state.Destinations){if(!transferTargets.TryGetValue(name,out var target))continue;target.Draft.Scene=document;target.Draft.Save();}if(Selected==null)canvas.SelectedId=null;Changed(true);Inspector();}
 Border? editorInstructions;
 Border CreateEditorInstructions(double width)
 {
  var rows=new StackPanel{Spacing=7};
  rows.Children.Add(new TextBlock{Text=L10n.Text("Instrucciones del editor"),FontSize=17,FontWeight=FontWeight.Bold});
  foreach(var line in new[]{
   "Clic para seleccionar. Arrastra para mover, usa los tiradores para cambiar el tamaño y el punto exterior para girar.",
   OperatingSystem.IsWindows()
    ? "Clic derecho sobre el objeto seleccionado alterna el marco naranja. Sobre otro lo selecciona y en vacío borra la selección."
    : "Doble clic para alternar la selección exclusiva.",
   "Ctrl + arrastrar mueve el lienzo. Ctrl + rueda amplía el lienzo o el objeto en selección exclusiva.",
   "Ctrl+D duplica · Supr elimina · Ctrl+Z deshace · Ctrl+Y rehace · Ctrl+S guarda.",
   "Activa Magnetismo en la barra inferior para alinear los objetos."
  }) rows.Children.Add(new TextBlock{Text=L10n.Text(line),TextWrapping=TextWrapping.Wrap,FontSize=12});
  var actions=new WrapPanel{ItemSpacing=6,LineSpacing=4};
  Button(actions,"Ocultar",()=>editorInstructions!.IsVisible=false);
  Button(actions,"No volver a mostrar",()=>SetEditorInstructions(false));
  rows.Children.Add(actions);
  return editorInstructions=new Border{Child=rows,Width=Math.Min(306,Math.Max(220,width-365)),
   Margin=new Thickness(16),Padding=new Thickness(12),CornerRadius=new CornerRadius(10),
   HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,
   Background=new SolidColorBrush(Color.Parse("#f21a202b")),IsVisible=!tutorialActive&&!Settings.EditorGuideHidden};
 }
 void SetEditorInstructions(bool show)
 {
  Settings.EditorGuideHidden=!show;
  if(editorInstructions!=null)editorInstructions.IsVisible=show&&!tutorialActive;
 }
 Control EditorFooter()
 {
  var row=new DockPanel{Margin=new Thickness(0,8,0,0)};
  var version=new TextBlock{Text="WirePulse "+UpdateService.InstalledVersion,FontSize=11,Opacity=.65,
   VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Right};
  DockPanel.SetDock(version,Dock.Right);row.Children.Add(version);
  var actions=new StackPanel{Orientation=Orientation.Horizontal,Spacing=6};
  Button(actions,"Fondo",()=>{canvas.SelectedId=Document.Items.FirstOrDefault(x=>x.IsBackground)?.Id;RefreshList();Inspector();canvas.InvalidateVisual();});
  var help=Button(actions,"?",()=>SetEditorInstructions(true));
  ToolTip.SetTip(help,L10n.Text("Mostrar instrucciones del editor"));
  Avalonia.Automation.AutomationProperties.SetName(help,L10n.Text("Mostrar instrucciones del editor"));
  row.Children.Add(actions);
  return row;
 }

 void RefreshList(){updating=true;objects.ItemsSource=Document.Items.Where(x=>!OperatingSystem.IsWindows()||!x.IsBackground).Reverse().ToArray();objects.ItemTemplate=new Avalonia.Controls.Templates.FuncDataTemplate<SceneItem>((x,_)=>{if(x==null)return new TextBlock();var row=new DockPanel{LastChildFill=true};var padlock=new Button{Content=x.Locked?"🔒":"🔓",Padding=new Thickness(7,3),Margin=new Thickness(6,0,0,0)};Avalonia.Automation.AutomationProperties.SetName(padlock,(x.Locked?"Desbloquear ":"Bloquear ")+x.Name);ToolTip.SetTip(padlock,L10n.Text(x.Locked?"Desbloquear objeto":"Bloquear objeto"));padlock.Click+=(_,e)=>{Checkpoint();x.Locked=!x.Locked;canvas.SelectedId=x.Id;Changed(true);Inspector();e.Handled=true;};DockPanel.SetDock(padlock,Dock.Right);row.Children.Add(padlock);var grip=new TextBlock{Text=L10n.Text("⠿"),Margin=new Thickness(0,0,7,0),Cursor=new Cursor(StandardCursorType.SizeAll),VerticalAlignment=VerticalAlignment.Center};ToolTip.SetTip(grip,L10n.Text("Arrastra para cambiar el orden de la capa"));if(!x.IsBackground)row.Children.Add(grip);row.Children.Add(new TextBlock{Text=(x.Visible?"● ":"◌ ")+x.Name,TextTrimming=TextTrimming.CharacterEllipsis,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(4)});var target=new Border{Child=row,Padding=new Thickness(0,2)};LayerDrop(target,x,grip);return target;});objects.SelectedItem=Selected;updating=false;}
 public void ReorderLayer(string source,string target,bool before){var order=Document.Items.AsEnumerable().Reverse().ToList();var item=order.FirstOrDefault(x=>x.Id==source);var destination=order.FirstOrDefault(x=>x.Id==target);if(item==null||item.IsBackground||destination==null||source==target)return;order.Remove(item);order.Insert(order.IndexOf(destination)+(before||destination.IsBackground?0:1),item);if(order.AsEnumerable().Reverse().SequenceEqual(Document.Items))return;Checkpoint();Document.Items=order.AsEnumerable().Reverse().ToList();canvas.SelectedId=source;Changed(true);Inspector();}
 void ClearDrop(){if(dropIndicator!=null){dropIndicator.BorderThickness=new Thickness(0);dropIndicator=null;}}
 void LayerDrop(Border row,SceneItem item,Control grip){
  grip.PointerPressed+=async(_,e)=>{if(!e.GetCurrentPoint(grip).Properties.IsLeftButtonPressed)return;e.Handled=true;layerDrag=item.Id;canvas.SelectedId=item.Id;objects.SelectedItem=item;Inspector();var data=new DataTransfer();data.Add(DataTransferItem.CreateText(item.Id));try{await DragDrop.DoDragDropAsync(e,data,DragDropEffects.Move);}finally{layerDrag=null;ClearDrop();}};
  DragDrop.SetAllowDrop(row,true);
  row.AddHandler(DragDrop.DragOverEvent,(_,e)=>{if(layerDrag==null){e.DragEffects=DragDropEffects.None;return;}e.DragEffects=DragDropEffects.Move;ClearDrop();dropIndicator=row;row.BorderBrush=Brushes.DeepSkyBlue;row.BorderThickness=e.GetPosition(row).Y<row.Bounds.Height/2?new Thickness(0,2,0,0):new Thickness(0,0,0,2);var point=e.GetPosition(objects);var scroll=objects.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault();if(scroll!=null&&(point.Y<20||point.Y>objects.Bounds.Height-20))scroll.Offset=new Vector(scroll.Offset.X,Math.Max(0,scroll.Offset.Y+(point.Y<20?-18:18)));e.Handled=true;});
  row.AddHandler(DragDrop.DropEvent,(_,e)=>{if(layerDrag is{} source){bool before=e.GetPosition(row).Y<row.Bounds.Height/2;ClearDrop();ReorderLayer(source,item.Id,before);e.Handled=true;}});
 }
 async Task Add(string kind,string? path=null){try{if(!CanAddInSession(kind))return;if(Document.Items.Count>=256)throw new InvalidOperationException("Este diseño ya tiene 256 objetos.");if(kind is "image" or "widget"){if(path==null){var files=await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions{Title=L10n.Text(kind=="image"?"Añadir imagen o GIF":"Añadir widget HTML o ZIP"),AllowMultiple=false,FileTypeFilter=[new FilePickerFileType(L10n.Text(kind=="image"?"Imágenes y GIF":"Widgets HTML")){Patterns=kind=="image"?["*.png","*.jpg","*.jpeg","*.webp","*.gif","*.bmp"]:["*.html","*.htm","*.zip"]}]});if(files.Count==0)return;path=files[0].TryGetLocalPath();}if(path==null)return;path=await Task.Run(()=>AssetStore.Import(path,kind=="widget"));}Checkpoint();var item=SceneDocument.New(kind,canvas.Bounds.Size,draft);if(path!=null){item.Asset=path;item.Name=Path.GetFileNameWithoutExtension(path);if(kind=="image"){using var image=new ImageFrames(path);double h=item.Width*canvas.Bounds.Width*image.Height/image.Width/canvas.Bounds.Height;item.Height=Math.Min(1,h);item.Width=item.Height*canvas.Bounds.Height*image.Width/image.Height/canvas.Bounds.Width;}}if(item.IsBackground)Document.Items.Insert(0,item);else Document.Items.Add(item);canvas.SelectedId=item.Id;TrackTutorialOrb(item);Changed(true);Inspector();}catch(Exception e){await Message("No se pudo añadir el objeto",e.Message);}}
 void RestoreDials(SceneItem item){
  Checkpoint();
  item.RestoreDials(draft.Specs.Where(spec=>spec.Kind=="slider"));
  Changed(true);
  Inspector();
 }
 Button? duplicateAction,deleteAction;
 void Inspector(){
if(duplicateAction!=null)duplicateAction.IsEnabled=Selected is {IsBackground:false};
if(deleteAction!=null)deleteAction.IsEnabled=Selected is {IsBackground:false,Locked:false};
if(useWindowsEditor){windowsInspectorRevision++;return;}
properties.Children.Clear();if(Selected is not{} item){properties.Children.Add(new TextBlock{Text=L10n.Text("Selecciona un objeto. Alt evita temporalmente el snapping. Ctrl+D duplica; Supr elimina."),TextWrapping=TextWrapping.Wrap});return;}
  void Label(string value)=>properties.Children.Add(new TextBlock{Text=L10n.Text(value),TextWrapping=TextWrapping.Wrap});
  void Text(string label,string value,Action<string> change,bool multiline=false){Label(label);var box=new TextBox{Text=value,AcceptsReturn=multiline,MinHeight=multiline?70:0};box.LostFocus+=(_,_)=>{if(box.Text==value)return;Checkpoint();change(box.Text??"");Changed(true);};properties.Children.Add(box);}
  void Toggle(string label,bool value,Action<bool> change){var box=new CheckBox{Content=L10n.Text(label),IsChecked=value};box.IsCheckedChanged+=(_,_)=>{Checkpoint();change(box.IsChecked==true);Changed(true);canvas.InvalidateVisual();};properties.Children.Add(box);}
  Label("Propiedades generales");
  if(!item.Locked&&!item.IsBackground&&TransferDisplays.Length>0){
   foreach(var copy in new[]{false,true}){
    var title=copy?"Copiar a otra pantalla":"Mover a otra pantalla";
    var menu=new ContextMenu();
    foreach(var display in TransferDisplays){
     var destination=new MenuItem{Header=display};
     destination.Click+=async(_,_)=>{try{TransferToDisplay(item,display,copy);}catch(Exception error){await Message(title,error.Message);}};
     menu.Items.Add(destination);
    }
    var transfer=new Button{Content=L10n.Text(title)};
    transfer.Click+=(_,_)=>menu.Open(transfer);
    properties.Children.Add(transfer);
   }
  }
  Text("Nombre",item.Name,x=>item.Name=x);Toggle("Visible",item.Visible,x=>item.Visible=x);if(!item.IsBackground){Toggle("Bloquear posición",item.Locked,x=>item.Locked=x);Toggle("Mantener proporciones",item.KeepAspect,x=>item.KeepAspect=x);
  var rotateButtons=new StackPanel{Orientation=Orientation.Horizontal,Spacing=6};Button(rotateButtons,"↶ 90°",()=>{Checkpoint();item.Rotation-=90;Changed();Inspector();});Button(rotateButtons,"↷ 90°",()=>{Checkpoint();item.Rotation+=90;Changed();Inspector();});Button(rotateButtons,"Sin giro",()=>{Checkpoint();item.Rotation=0;Changed();Inspector();});properties.Children.Add(rotateButtons);}
  var actions=new WrapPanel{ItemSpacing=6,LineSpacing=6};if(!item.IsBackground)Button(actions,"Eliminar",Delete);Button(actions,"Restaurar diales",()=>RestoreDials(item));if(!item.IsBackground){foreach(var (label,direction) in FlipActions)Button(actions,label,()=>Flip(item,direction));Button(actions,"Centrar",()=>{Checkpoint();item.X=(1-item.Width)/2;item.Y=(1-item.Height)/2;Changed();});Button(actions,"Encajar",()=>{Checkpoint();var r=item.Bounds(canvas.Bounds.Size);double scale=Math.Min(canvas.Bounds.Width*.85/r.Width,canvas.Bounds.Height*.85/r.Height);r=new Rect((canvas.Bounds.Width-r.Width*scale)/2,(canvas.Bounds.Height-r.Height*scale)/2,r.Width*scale,r.Height*scale);item.SetBounds(r,canvas.Bounds.Size);Changed();});Button(actions,"Al frente",()=>{Checkpoint();Document.Items.Remove(item);Document.Items.Add(item);Changed(true);});Button(actions,"Al fondo",()=>{Checkpoint();Document.Items.Remove(item);Document.Items.Insert(0,item);Changed(true);});}properties.Children.Add(actions);
  if(item.Kind=="text")Text("Texto",item.Text,x=>item.Text=x,true);
  var textSolid=ColorDialog.Button(this,item.Color,x=>{Checkpoint();item.Color=x;Changed();});
  if(item.Kind=="text")properties.Children.Add(textSolid);
  if(item.Kind is "text" or "clock" or "lyrics"){Label("Fuente");var fonts=new ComboBox{ItemTemplate=LocalizedChoices.Template,ItemsSource=new[]{"System"}.Concat(FontManager.Current.SystemFonts.Select(x=>x.Name)).Distinct().OrderBy(x=>x),SelectedItem=item.Font,HorizontalAlignment=HorizontalAlignment.Stretch};fonts.SelectionChanged+=(_,_)=>{Checkpoint();item.Font=fonts.SelectedItem?.ToString()??"System";Changed();};properties.Children.Add(fonts);}
  Range("Opacidad",item.Opacity,0,1,.01,x=>item.Opacity=x);
  Label("Apariencia y comportamiento");
  if(item.IsBackground)Choice("Tipo de fondo",["stars","mesh","neko","aurora","gaia","cover","custom","media","desktop"],["Estrellas","Malla","Neko Rain","Aurora","Gaia","Gradiente de portada","Gradiente personalizado","Foto/Video","Fondo del sistema"],item.BackgroundMode,v=>item.BackgroundMode=v);
  if(item is { IsBackground:true, BackgroundMode:"cover" or "custom" }){
   Range("Brillo del gradiente",item.CoverBrightness,0,100,1,v=>item.CoverBrightness=v);
   Range("Velocidad de animación",item.GradientSpeed,.1,3,.1,v=>item.GradientSpeed=v);
  }
  if(item.Kind is "orb" or "spectrum")Choice("Canal de audio",["both","left","right"],["Ambos","Izquierdo","Derecho"],item.AudioChannel,v=>item.AudioChannel=v);
  if(item.Kind=="spectrum"){
   Choice("Tipo de espectro",["original","minimal"],["Original","Minimalista"],item.SpectrumMode,v=>item.SpectrumMode=v);
   if(item.SpectrumMode=="minimal"){Label("Color minimalista");properties.Children.Add(ColorDialog.Button(this,item.Color,v=>{Checkpoint();item.Color=v;Changed();}));}
  }
  if(item.Kind=="orb"){
   Choice("Tipo de orbe",["original","image"],["Original","Orbe con imagen"],item.OrbMode,v=>item.OrbMode=v);
   var textureButton=new Button{Content=L10n.Text("Elegir textura…")};
   textureButton.Click+=async(_,_)=>{try{
    var files=await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions{Title=L10n.Text("Elegir textura…"),AllowMultiple=false,FileTypeFilter=[new FilePickerFileType("Imagen"){Patterns=["*.png","*.jpg","*.jpeg","*.webp","*.bmp"]}]});
    if(files.FirstOrDefault()?.TryGetLocalPath() is not{} path)return;
    var texture=await Task.Run(()=>AssetStore.Import(path,false));
    Checkpoint();item.Asset=texture;item.OrbMode="image";Changed(true);Inspector();
   }catch(Exception e){await Message("No se pudo abrir la imagen",e.Message);}};
   if(item.OrbMode=="image")properties.Children.Add(textureButton);
  }
  if(item is {IsBackground:true,BackgroundMode:"media" or "desktop"}){
   if(item.BackgroundMode=="media")MediaProperties(item);
   Range("Oscurecer fondo",item.MediaDim,0,100,1,v=>item.MediaDim=v);
   Toggle("Pulso de brillo",item.MediaPulse,v=>item.MediaPulse=v);
   Range("Intensidad del pulso",item.MediaPulseIntensity,0,100,1,v=>item.MediaPulseIntensity=v);
  }
  if(item is {IsBackground:true,BackgroundMode:"custom"})properties.Children.Add(GradientEditor.Create(this,()=>item.Gradients.GetValueOrDefault("color")??new(true),g=>{item.Gradients["color"]=g;Changed();},Checkpoint,"#361870",true,inline:true));
  if(item.Kind=="card"){Label("Leer metadatos de");var sources=new ComboBox{ItemTemplate=LocalizedChoices.Template,ItemsSource=new[]{"Automático","Ninguno","Apple Music","Spotify","Cider"},SelectedItem=original.MediaSource,HorizontalAlignment=HorizontalAlignment.Stretch};sources.SelectionChanged+=(_,_)=>{original.MediaSource=sources.SelectedItem?.ToString()??"Automático";original.Save();draft.MediaSource=original.MediaSource;};properties.Children.Add(sources);}
  if(item.Kind=="lyrics"){
   Toggle("Ocultar si no se encuentra la letra",item.HideMissingLyrics,v=>item.HideMissingLyrics=v);
   Range("Tamaño de texto (0 = automático)",item.TextSize,0,512,1,v=>item.TextSize=v);
   var colorGroup=new StackPanel{Spacing=4};
   colorGroup.Children.Add(new TextBlock{Text=L10n.Text("Color del texto")});
   colorGroup.Children.Add(textSolid);
   properties.Children.Add(colorGroup);
   properties.Children.Add(GradientEditor.Create(this,()=>item.Gradients.GetValueOrDefault("color")??new(),g=>{item.Gradients["color"]=g;Changed();},Checkpoint,item.Color,gradientState:on=>colorGroup.IsVisible=!on,inline:true));
  }
  string group=item.Kind switch{"orb"=>"Orbe","spectrum"=>"Espectro","card"=>"Tarjeta","clock"=>"Reloj","stars" or "mesh" or "background"=>"Fondo animado",_=>""};
  foreach(var spec in draft.Specs.Where(s=>s.Group==group&&item.ShowsStyle(s.Key)&&!LayoutKeys.Contains(s.Key)&&s.Kind!="image"&&s.Key is not("sphere" or "spectrum" or "card" or "clockshow" or "bgshow"))){var value=item.Style.GetValueOrDefault(spec.Key)??spec.Value;
   if(spec.Kind=="color"){
    var solid=new StackPanel{Spacing=4};
    solid.Children.Add(new TextBlock{Text=L10n.Text(spec.Title)});
    solid.Children.Add(ColorDialog.Button(this,value?.GetValue<string>()??"#ffffff",x=>{Checkpoint();item.Style[spec.Key]=JsonValue.Create(x);Changed();}));
    properties.Children.Add(solid);
    properties.Children.Add(GradientEditor.Create(this,()=>item.Gradients.GetValueOrDefault(spec.Key)??new(),g=>{item.Gradients[spec.Key]=g;Changed();},Checkpoint,value?.GetValue<string>()??"#ffffff",gradientState:on=>solid.IsVisible=!on,inline:true));
   }
   else if(spec.Kind is "bool" or "toggle"){bool on=value is JsonValue v&&(v.TryGetValue<bool>(out var b)?b:v.TryGetValue<double>(out var n)&&n>.5);Toggle(spec.Title,on,x=>item.Style[spec.Key]=JsonValue.Create(x));}
   else if(spec.Kind=="slider")Range(spec.Title,value?.GetValue<double>()??0,spec.Min,spec.Max,spec.Step,x=>item.Style[spec.Key]=JsonValue.Create(x));
  }
  if(item.Kind=="text"){
   properties.Children.Add(GradientEditor.Create(this,()=>item.Gradients.GetValueOrDefault("color")??new(),g=>{item.Gradients["color"]=g;Changed();},Checkpoint,item.Color,gradientState:on=>textSolid.IsVisible=!on,inline:true));
   Range("Tamaño de texto (0 = automático)",item.TextSize,0,512,1,v=>item.TextSize=v);Toggle("Negrita",item.TextBold,v=>item.TextBold=v);Toggle("Cursiva",item.TextItalic,v=>item.TextItalic=v);
  }
   void Choice(string label,string[] ids,string[] names,string value,Action<string> set){Label(label);var choice=new ComboBox{ItemsSource=names,ItemTemplate=LocalizedChoices.Template,SelectedIndex=Array.IndexOf(ids,value),HorizontalAlignment=HorizontalAlignment.Stretch};choice.SelectionChanged+=(_,_)=>{if(choice.SelectedIndex<0)return;Checkpoint();set(ids[choice.SelectedIndex]);Changed();if(label is "Tipo de fondo" or "Tipo de espectro" or "Tipo de orbe")Inspector();};properties.Children.Add(choice);}
  if(item.Kind=="text"){
   Choice("Alineación",["left","center","right"],["Izquierda","Centro","Derecha"],item.TextAlign,v=>item.TextAlign=v);
   Choice("Animación de texto",TextMotion.Modes,["Sin animación","Flotar","Pulso","Máquina de escribir","Desplazar"],item.TextAnimation,v=>item.TextAnimation=v);
   Range("Velocidad de animación",item.TextSpeed,.1,5,.1,v=>item.TextSpeed=v);Range("Distancia de animación",item.TextDistance,0,200,1,v=>item.TextDistance=v);
  }
 }
 void MediaProperties(SceneItem item){
  var name=new TextBlock{Text=item.Asset.Length==0?L10n.Text("Sin archivo"):Path.GetFileName(item.Asset),TextWrapping=TextWrapping.Wrap};
  properties.Children.Add(name);
  var files=new WrapPanel{ItemSpacing=6,LineSpacing=6};
  Button(files,"Elegir archivo…",async()=>{
   var result=await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions{Title=L10n.Text("Imágenes, GIF y vídeo"),
      FileTypeFilter=[new FilePickerFileType(L10n.Text("Imágenes, GIF y vídeo")){Patterns=["*.png","*.jpg","*.jpeg","*.webp","*.bmp","*.gif","*.mp4","*.m4v","*.mov","*.wmv","*.avi","*.webm","*.mkv"]}]});
   if(result.FirstOrDefault()?.TryGetLocalPath() is{} path)await SetMedia(()=>AssetStore.ImportMediaAsync(path));
  });
  Button(files,"Quitar fondo",()=>{SetBackgroundAsset(item,"");Inspector();});
  properties.Children.Add(files);
  properties.Children.Add(new TextBlock{Text=L10n.Text("Los vídeos se reproducen en bucle y sin audio."),TextWrapping=TextWrapping.Wrap});

  async Task SetMedia(Func<Task<string>> load){
   files.IsEnabled=false;
   try{var asset=await load();if(Document.Items.Contains(item)){SetBackgroundAsset(item,asset);Inspector();}}
   catch(Exception e){await Message("No se pudo abrir el fondo",e.Message);}
   finally{files.IsEnabled=true;}
  }
 }
 void SetBackgroundAsset(SceneItem item,string asset){if(item.Asset==asset)return;Checkpoint();item.Asset=asset;Changed();}
 public static readonly HashSet<string> LayoutKeys=["sphereX","sphereY","spectrumX","spectrumY","cardX","cardY","clockX","clockY","radius","spectrumWidth","spectrumHeight","cardscale","clocksize"];
 static readonly (string Label,string Direction)[] FlipActions=[("Invertir a la izquierda","left"),("Invertir a la derecha","right"),("Invertir arriba","up"),("Invertir abajo","down")];
 void Flip(SceneItem? item,string direction){
  if(item is null or { Locked:true } or { IsBackground:true })return;
  bool x=direction switch{"left"=>true,"right"=>false,_=>item.FlipX};
  bool y=direction switch{"up"=>true,"down"=>false,_=>item.FlipY};
  if(x==item.FlipX&&y==item.FlipY)return;
  Checkpoint();item.FlipX=x;item.FlipY=y;Changed();
 }
 void Duplicate(){if(Selected is not { IsBackground:false } item)return;Checkpoint();var copy=item.Clone();copy.Id=Guid.NewGuid().ToString("N");copy.Name+=" · copia";copy.X+=.02;copy.Y+=.02;copy.Locked=false;Document.Items.Add(copy);canvas.SelectedId=copy.Id;Changed(true);Inspector();}
 void Delete(){if(Selected is not{Locked:false,IsBackground:false} item)return;Checkpoint();Document.Items.Remove(item);canvas.SelectedId=null;Changed(true);Inspector();}
 void Keys(object? sender,KeyEventArgs e){if(timelineDraft!=null){e.Handled=true;return;}if(e.Source is Avalonia.Visual source&&(source is TextBox or NumericUpDown||Avalonia.VisualTree.VisualExtensions.GetVisualAncestors(source).Any(x=>x is TextBox or NumericUpDown)))return;bool control=e.KeyModifiers.HasFlag(KeyModifiers.Control);
if(useWindowsEditor&&e.Key==Key.Escape){windowsCloseRequested=true;e.Handled=true;return;}
if(e.Key==Key.Escape){Finish(false);e.Handled=true;return;}if(control&&e.Key==Key.S){Finish(true);e.Handled=true;}else if(control&&e.Key==Key.D){Duplicate();e.Handled=true;}else if(control&&e.Key==Key.Z){History(undo,redo);e.Handled=true;}else if(control&&e.Key==Key.Y){History(redo,undo);e.Handled=true;}else if(e.Key is Key.Delete or Key.Back){Delete();e.Handled=true;}else if(Selected is{Locked:false} item&&e.Key is Key.Left or Key.Right or Key.Up or Key.Down){Checkpoint();double step=e.KeyModifiers.HasFlag(KeyModifiers.Shift)?10:1;var delta=e.Key switch{Key.Left=>new Vector(-step,0),Key.Right=>new Vector(step,0),Key.Up=>new Vector(0,-step),_=>new Vector(0,step)};item.SetBounds(item.Bounds(canvas.Bounds.Size).Translate(delta),canvas.Bounds.Size);Changed();e.Handled=true;}}
 Task CompleteEditing(bool save)
 {
  if(finished)return Task.CompletedTask;
  if(timelineDraft!=null&&save)return Task.CompletedTask;
  if(save)PersistDesign();
  else{
   draft.Scene=original.Scene?.Clone()??SceneDocument.Migrate(original,canvas.Bounds.Size);
   draft.Save();
   foreach(var target in transferTargets.Values){target.Draft.Scene=target.Baseline.Clone();target.Draft.Save();}
  }
  finished=true;
  var animations=new List<Task>();
  foreach(var window in secondaryCanvases.Values.Append(this)){
   if(window.Content is not Grid root)continue;
   foreach(var child in root.Children){
    if(child is EditorViewport viewport)animations.Add(viewport.ReturnToDesktop());
    else child.IsVisible=false;
   }
  }
  return CloseAfterTransition(animations);
 }
 async Task CloseAfterTransition(List<Task> animations)
 {
  await Task.WhenAll(animations);
  if(IsVisible)Close();
 }
 async void Finish(bool save){if(finished)return;if(!save&&initial!=Snapshot()){var confirm=new Window{Title=L10n.Text("Descartar cambios"),Width=360,Height=170,WindowStartupLocation=WindowStartupLocation.CenterOwner,CanResize=false};var p=new StackPanel{Margin=new Thickness(20),Spacing=12};p.Children.Add(new TextBlock{Text=L10n.Text("¿Descartar los cambios de este diseño?"),TextWrapping=TextWrapping.Wrap});var buttons=new StackPanel{Orientation=Orientation.Horizontal,Spacing=8};Button(buttons,"Seguir editando",()=>confirm.Close(false));Button(buttons,"Descartar",()=>confirm.Close(true));p.Children.Add(buttons);confirm.Content=p;if(!await confirm.ShowDialog<bool>(this))return;}await CompleteEditing(save);}
 async Task Message(string title,string message){var dialog=new Window{Title=L10n.Text(title),Width=440,Height=200,WindowStartupLocation=WindowStartupLocation.CenterOwner};var p=new StackPanel{Margin=new Thickness(20),Spacing=14};p.Children.Add(new TextBlock{Text=L10n.Text(message),TextWrapping=TextWrapping.Wrap});Button(p,"Aceptar",()=>dialog.Close());dialog.Content=p;await dialog.ShowDialog(this);}
}
