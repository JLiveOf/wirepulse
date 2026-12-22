using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform;
using Avalonia.VisualTree;
using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
namespace WirePulse;

public sealed partial class EditorWindow {
 internal const string TutorialAdd="Abre «Añadir» en la barra inferior y elige «Orbe».";
 readonly bool tutorialActive;
 bool CanAddInSession(string kind)=>(kind!="avatar"||LocalAvatar.Ready)&&kind!="background"&&(!tutorialActive||kind=="orb");
 readonly HashSet<string> tutorialOrbIds=[];
 Action? tutorialChanged;
 SceneItem? TutorialOrb=>Document.Items.LastOrDefault(item=>tutorialOrbIds.Contains(item.Id));
 bool TutorialHasOrb=>TutorialOrb!=null;
 internal bool TutorialCompleted{get;private set;}
 void TrackTutorialOrb(SceneItem item){if(tutorialActive&&item.Kind=="orb")tutorialOrbIds.Add(item.Id);}
 bool useWindowsEditor,windowsCloseRequested;int windowsInspectorRevision;PixelRect windowsScreen;double windowsScaling;string? windowsGesture;string windowsOriginalSnapshot="";
 readonly FramePacer windowsPreviewPacer=new();bool windowsPreviewActive=true;double windowsPreviewHz,windowsPreviewRead;
 void ScheduleWindowsPreview(){double clock=Stopwatch.GetTimestamp()/(double)Stopwatch.Frequency;if(windowsPreviewHz==0||clock-windowsPreviewRead>=2){windowsPreviewHz=DisplayTiming.RefreshRate(windowsScreen);windowsPreviewRead=clock;}RequestAnimationFrame(_=>{if(!windowsPreviewActive)return;double target=draft.On("unlimitedfps")?windowsPreviewHz:Math.Min(windowsPreviewHz,Math.Clamp(draft.N("fps"),15,360));if(draft.RenderProfile=="Ligero")target=Math.Min(target,60);preview.SetFrameLimit(target);double now=Stopwatch.GetTimestamp()/(double)Stopwatch.Frequency;if(windowsPreviewPacer.Due(now,target))preview.Advance(now);ScheduleWindowsPreview();});}
 internal bool WindowsEditorEnabled=>useWindowsEditor;
 internal PixelRect WindowsScreen=>windowsScreen;
 internal Settings WindowsOriginal=>original;
 static readonly JsonSerializerOptions WindowsJson=new(){PropertyNamingPolicy=JsonNamingPolicy.CamelCase};
 void WindowsCheckpoint(JsonObject request){string? gesture=request["gesture"]?.GetValue<string>();if(gesture==null||gesture!=windowsGesture)Checkpoint();windowsGesture=gesture;}
 JsonNode WindowsSnapshot()=>JsonSerializer.SerializeToNode(new{
  timeReady=timelineDraft==null||!preview.GetVisualDescendants().OfType<SpatialView>().Any(v=>v.WaitingForFrame),version=UpdateService.InstalledVersion,language=L10n.Language,tutorial=tutorialActive?TutorialHasOrb?2:1:0,mediaSource=original.MediaSource,open=!finished&&IsVisible,savedUnchanged=JsonSerializer.Serialize(original.Scene)==windowsOriginalSnapshot,selectedId=canvas.SelectedId,selected=Selected,dirty=Snapshot()!=initial,revision=windowsInspectorRevision,
  gaiaLocation=GaiaLocation.Status,transferDisplays=TransferDisplays,items=Document.Items.AsEnumerable().Reverse(),defaults=draft.Values,kinds=AvailableKinds(),avatarReady=LocalAvatar.Ready,snap=canvas.Snapping,canUndo=undo.Count>0,canRedo=redo.Count>0,
  closeRequested=windowsCloseRequested,owner=TryGetPlatformHandle()?.Handle.ToInt64()??0,hostProcess=Environment.ProcessId,
  screen=new{x=windowsScreen.X,y=windowsScreen.Y,width=windowsScreen.Width,height=windowsScreen.Height,scaling=windowsScaling},
  specs=draft.Specs.Where(s=>(Selected?.ShowsStyle(s.Key)??true)&&!LayoutKeys.Contains(s.Key)&&s.Kind is not("image" or "file")&&s.Key is not("sphere" or "spectrum" or "card" or "clockshow" or "bgshow")).Select(s=>new{key=s.Key,title=s.Title,kind=s.Kind,group=s.Group,min=s.Min,max=s.Max,step=s.Step,value=s.Value}),
  rendererIdentity=preview.GetVisualDescendants().OfType<SceneNode>().FirstOrDefault(n=>n.View?.Configuration.On("sphere")==true)?.View is{} view?System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(view):0
 },WindowsJson)!;
 internal JsonNode WindowsRequest(JsonObject request){
  if(finished)return WindowsSnapshot();
  string op=request["op"]?.GetValue<string>()??"editor-get";
  string? id=request["id"]?.GetValue<string>();var item=id==null?Selected:Document.Items.FirstOrDefault(x=>x.Id==id);
  if(timelineDraft!=null && op is not ("editor-get" or "editor-time-preview" or "editor-time-exit" or "editor-cancel"))return WindowsSnapshot();
  switch(op){
   case "editor-get":break;
   case "editor-timeline" when !tutorialActive:{
    var list=TimePulse.List(original);
    timelineDraft=Document.Clone();canvas.SelectedId=null;
    historyViewport.ShowHistory(list["history"]!.AsArray(),-1,true);
    return list;
   }
   case "editor-time-preview" when timelineDraft!=null:{
    int index=request["value"]!.GetValue<int>();
    draft.Scene=index<0?timelineDraft.Clone():TimePulse.Load(original,index);
    draft.Save();historyViewport.ShowHistory(TimePulse.List(original)["history"]!.AsArray(),index,request["animate"]?.GetValue<bool>()!=false);
    break;
   }
   case "editor-time-exit" when timelineDraft!=null:{
    var selectedVersion=Document;draft.Scene=timelineDraft;timelineDraft=null;
    if(request["value"]?.GetValue<bool>()==true){Checkpoint();draft.Scene=selectedVersion;}
    historyViewport.ShowHistory(null,-1,true);Changed(true);Inspector();break;
   }
   case "editor-gaia-location":
    if(item is not {IsBackground:true,BackgroundMode:"gaia"})throw new ArgumentException("Selecciona Gaia");
    GaiaLocation.Toggle();
    break;
   case "editor-media-source":{if(item?.Kind!="card")throw new ArgumentException("Selecciona la tarjeta musical");string source=request["value"]!.GetValue<string>();if(source is not ("Automático" or "Ninguno" or "Apple Music" or "Spotify" or "Cider"))throw new ArgumentException("Proveedor desconocido");original.MediaSource=source;original.Save();draft.MediaSource=source;break;}
   case "editor-test-focus":if(Program.Option("--winui-editor-test-output")==null)throw new InvalidOperationException("Solo para pruebas");Activate();break;
   case "editor-tutorial-orb":if(TutorialOrb is {} orb){canvas.SelectedId=orb.Id;RefreshList();Inspector();canvas.InvalidateVisual();}break;
   case "editor-guide":SetEditorInstructions(true);break;
   case "editor-select":canvas.SelectedId=id;RefreshList();Inspector();canvas.InvalidateVisual();windowsGesture=null;break;
   case "editor-gradient":{if(item==null)throw new InvalidOperationException("Selecciona un objeto");string key=request["key"]!.GetValue<string>();if(key!="color"&&!draft.Specs.Any(s=>s.Key==key&&s.Kind=="color"))throw new ArgumentException("Propiedad desconocida");var gradient=request["value"]!.Deserialize<GradientSpec>(WindowsJson)?.Clean()??new();WindowsCheckpoint(request);item.Gradients[key]=gradient;Changed();break;}
   case "editor-style":{
    if(item==null)throw new InvalidOperationException("Selecciona un objeto");string key=request["key"]!.GetValue<string>();
    string group=item.Kind switch{"avatar"=>"Avatar 3D","background" when item.BackgroundMode=="gaia"=>"Gaia","orb"=>"Orbe","spectrum"=>"Espectro","card"=>"Tarjeta","clock"=>"Reloj","stars" or "mesh" or "background"=>"Fondo animado",_=>""};
    var spec=draft.Specs.FirstOrDefault(s=>s.Key==key&&s.Group==group&&item.ShowsStyle(key)&&!LayoutKeys.Contains(key))??throw new ArgumentException("Propiedad no disponible");JsonNode? value;
    if(spec.Kind=="slider"){double number=request["value"]!.GetValue<double>();if(!double.IsFinite(number))throw new ArgumentException("Valor inválido");value=JsonValue.Create(Math.Clamp(number,spec.Min,spec.Max));}
    else if(spec.Kind is "bool" or "toggle")value=JsonValue.Create(request["value"]!.GetValue<bool>());
    else if(spec.Kind=="color"){string color=request["value"]!.GetValue<string>();if(!Avalonia.Media.Color.TryParse(color,out _))throw new ArgumentException("Color inválido");value=JsonValue.Create(color);}
    else throw new ArgumentException("Control no compatible");
    if(!JsonNode.DeepEquals(item.Style.GetValueOrDefault(key)??spec.Value,value)){WindowsCheckpoint(request);item.Style[key]=value;Changed();}break;
   }
   case "editor-background-media":
    if(item is not {IsBackground:true,BackgroundMode:"media"} || request["asset"] is not JsonValue backdrop)throw new ArgumentException("Selecciona un fondo Foto/Video");
    SetBackgroundAsset(item,backdrop.GetValue<string>());Inspector();break;
   case "editor-texture":{
    if(item?.Kind!="orb"||request["asset"] is not JsonValue texture)throw new ArgumentException("Elige un orbe y una imagen");
    WindowsCheckpoint(request);item.Asset=texture.GetValue<string>();item.OrbMode="image";Changed(true);Inspector();break;
   }
   case "editor-property":{
    if(item==null)throw new InvalidOperationException("Selecciona un objeto");string key=request["key"]!.GetValue<string>();var value=request["value"];
    WindowsCheckpoint(request);
    switch(key){
     case "mediaPulse" when item is { IsBackground:true, BackgroundMode:"media" }:item.MediaPulse=value!.GetValue<bool>();break;
     case "mediaPulseIntensity" when item is { IsBackground:true, BackgroundMode:"media" }:item.MediaPulseIntensity=ReadPercent();break;
     case "mediaDim" when item is { IsBackground:true, BackgroundMode:"media" }:item.MediaDim=ReadPercent();break;
     case "coverBrightness" when item.IsBackground:item.CoverBrightness=Math.Clamp(value!.GetValue<double>(),0,100);break;
     case "gradientSpeed" when item.IsBackground:item.GradientSpeed=Math.Clamp(value!.GetValue<double>(),.1,3);break;
     case "backgroundMode" when item.IsBackground:item.SelectBackground(ReadChoice("stars","mesh","neko","aurora","gaia","cover","custom","media","desktop"));break;
     case "spectrumMode" when item.Kind=="spectrum":item.SpectrumMode=ReadChoice("original","minimal");break;
     case "orbMode" when item.Kind=="orb":item.OrbMode=ReadChoice("original","image");break;
     case "audioChannel" when item.Kind is "orb" or "spectrum":item.AudioChannel=ReadChoice("both","left","right");break;
     case "hideMissingLyrics" when item.Kind=="lyrics":item.HideMissingLyrics=value!.GetValue<bool>();break;
     case "textSize":item.TextSize=Math.Clamp(value!.GetValue<double>(),0,512);break;
     case "textBold":item.TextBold=value!.GetValue<bool>();break;case "textItalic":item.TextItalic=value!.GetValue<bool>();break;
     case "textAlign":item.TextAlign=value!.GetValue<string>() is var align && align is "left" or "center" or "right"?align:"center";break;
     case "textAnimation":item.TextAnimation=TextMotion.Modes.Contains(value!.GetValue<string>())?value!.GetValue<string>():"none";break;
     case "textSpeed":item.TextSpeed=Math.Clamp(value!.GetValue<double>(),.1,5);break;case "textDistance":item.TextDistance=Math.Clamp(value!.GetValue<double>(),0,200);break;
     case "opacity":item.Opacity=Math.Clamp(value!.GetValue<double>(),0,1);break;
     case "rotation":{double angle=value!.GetValue<double>();if(!double.IsFinite(angle))throw new ArgumentException("Ángulo inválido");item.Rotation=angle%360;break;}
     case "visible":item.Visible=value!.GetValue<bool>();break;case "locked":item.Locked=value!.GetValue<bool>();break;case "keepAspect":item.KeepAspect=value!.GetValue<bool>();break;
     case "name":item.Name=value!.GetValue<string>();break;case "text":item.Text=value!.GetValue<string>();break;case "font":item.Font=value!.GetValue<string>();break;
     case "color":{string color=value!.GetValue<string>();if(!Avalonia.Media.Color.TryParse(color,out _))throw new ArgumentException("Color inválido");item.Color=color;break;}
     default:throw new ArgumentException("Propiedad desconocida");
    }Changed(true);if(key is "orbMode" or "spectrumMode" or "backgroundMode" or "visible")Inspector();break;
    double ReadPercent(){double v=value!.GetValue<double>();return double.IsFinite(v)?Math.Clamp(v,0,100):throw new ArgumentException("Valor inválido");}
    string ReadChoice(params string[] choices){var v=value!.GetValue<string>();return choices.Contains(v)?v:throw new ArgumentException("Opción desconocida");}
   }
   case "editor-order":{
    var ids=request["ids"]!.AsArray().Select(x=>x!.GetValue<string>()).ToArray();var map=Document.Items.ToDictionary(x=>x.Id);
    if(ids.Length!=map.Count||ids.Distinct().Count()!=map.Count||ids.Any(x=>!map.ContainsKey(x)))throw new ArgumentException("Orden de capas inválido");
    ids=ids.OrderBy(id=>map[id].IsBackground).ToArray();
    if(!Document.Items.AsEnumerable().Reverse().Select(x=>x.Id).SequenceEqual(ids)){Checkpoint();Document.Items=ids.Reverse().Select(x=>map[x]).ToList();Changed(true);Inspector();}windowsGesture=null;break;
   }
   case "editor-undo":History(undo,redo);windowsGesture=null;break;case "editor-redo":History(redo,undo);windowsGesture=null;break;
   case "editor-move-display":case "editor-copy-display":TransferToDisplay(item,request["value"]?.GetValue<string>()??"",op=="editor-copy-display");break;
   case "editor-duplicate":Duplicate();windowsGesture=null;break;case "editor-delete":Delete();windowsGesture=null;break;
   case "editor-flip":Flip(item,request["key"]?.GetValue<string>()??"");windowsGesture=null;break;
   case "editor-restore-dials":if(item!=null)RestoreDials(item);windowsGesture=null;break;
   case "editor-center":if(item!=null){Checkpoint();item.X=(1-item.Width)/2;item.Y=(1-item.Height)/2;Changed();}break;
   case "editor-fit":if(item!=null){Checkpoint();var r=item.Bounds(canvas.Bounds.Size);double scale=Math.Min(canvas.Bounds.Width*.85/r.Width,canvas.Bounds.Height*.85/r.Height);item.SetBounds(new Rect((canvas.Bounds.Width-r.Width*scale)/2,(canvas.Bounds.Height-r.Height*scale)/2,r.Width*scale,r.Height*scale),canvas.Bounds.Size);Changed();}break;
   case "editor-front":case "editor-back":if(item is {IsBackground:false}){Checkpoint();Document.Items.Remove(item);if(op=="editor-front")Document.Items.Add(item);else Document.Items.Insert(0,item);Changed(true);}break;
   case "editor-snap":canvas.Snapping=request["value"]!.GetValue<bool>();draft.EditorSnap=canvas.Snapping;canvas.InvalidateVisual();break;
   case "editor-add":{
    string kind=request["kind"]!.GetValue<string>();
    if(!CanAddInSession(kind))throw new InvalidOperationException(L10n.Text("Durante el tutorial solo puedes añadir un orbe."));

    if(Document.Items.Count>=256)throw new InvalidOperationException("El diseño admite como máximo 256 objetos");if(!AvailableKinds().ContainsKey(kind))throw new ArgumentException("Tipo desconocido");
    string? asset=request["asset"]?.GetValue<string>();if(kind is "image" or "widget"&&asset==null)throw new ArgumentException("Elige un archivo");
    var added=SceneDocument.New(kind,canvas.Bounds.Size,draft);if(asset!=null){added.Asset=asset;added.Name=Path.GetFileNameWithoutExtension(asset);if(kind=="image"){using var image=new ImageFrames(asset);added.Height=Math.Min(1,added.Width*canvas.Bounds.Width*image.Height/image.Width/canvas.Bounds.Height);added.Width=added.Height*canvas.Bounds.Height*image.Width/image.Height/canvas.Bounds.Width;}}
    Checkpoint();if(added.IsBackground)Document.Items.Insert(0,added);else Document.Items.Add(added);canvas.SelectedId=added.Id;TrackTutorialOrb(added);Changed(true);Inspector();break;
   }
   case "editor-save":_=CompleteEditing(true);break;
   case "editor-discard":_=CompleteEditing(false);break;
   case "editor-continue":windowsCloseRequested=false;break;
   default:throw new ArgumentException("Acción del editor desconocida");
  }
  return WindowsSnapshot();
 }
}

