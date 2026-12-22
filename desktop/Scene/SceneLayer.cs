using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
namespace WirePulse;

public sealed class SceneLayer:Panel,IDisposable {
 Settings settings;readonly Spectrum spectrum;readonly MediaService media;readonly Dictionary<string,SceneNode> nodes=[];readonly RenderStatistics stats=new();readonly Counter counter;SceneNode[] playbackNodes=[];double previous;bool suspended,splash;
 internal bool MeasuresContinuousDrawing=>playbackNodes.Any(n=>n.IsAnimatedVisualizer && n.View!=null);
 public RenderStatistics Statistics=>playbackNodes.Where(n=>n.IsAnimatedVisualizer&&n.View!=null).Select(n=>n.View!.Statistics).Where(s=>s.Frames>0).OrderByDescending(s=>s.Frames).FirstOrDefault()??stats;
 internal object ObjectStatistics=>new {
  total=nodes.Count,
  visible=nodes.Values.Count(n=>n.IsVisible&&n.Opacity>0),
  stillImages=nodes.Values.Count(n=>n.IsStillImage),
  gifs=nodes.Values.Count(n=>n.IsAnimatedImage),
  videos=nodes.Values.Count(n=>n.IsVideo),
  widgets=nodes.Values.Count(n=>n.IsWidget)
 };
 public long VideoFrames=>nodes.Values.Sum(n=>n.VideoFrames);
 public string EngineStatus=>string.Join(" | ",nodes.Values.Where(n=>n.View!=null).Select(n=>n.View!.EngineStatus).Distinct());
 bool editorOverflow;
 internal void Bind(Settings source,bool editing,bool paused){
  settings=source;editorOverflow=editing;ClipToBounds=!editing;previous=0;suspended=paused;
  foreach(var node in nodes.Values)node.root=source;
  Refresh();
 }
 public SceneLayer(Settings settings,Spectrum spectrum,MediaService media,bool editorOverflow=false){this.editorOverflow=editorOverflow;this.settings=settings;this.spectrum=spectrum;this.media=media;ClipToBounds=!editorOverflow;counter=new Counter(stats);Children.Add(counter);Refresh();}
 public void Refresh(){var items=settings.Scene?.Items??[];var ids=items.Select(x=>x.Id).ToHashSet();foreach(var id in nodes.Keys.Where(x=>!ids.Contains(x)).ToArray()){Children.Remove(nodes[id]);nodes[id].Dispose();nodes.Remove(id);}int index=0;foreach(var item in items.OrderBy(x=>!x.IsBackground)){if(!nodes.TryGetValue(item.Id,out var node)){node=new SceneNode(item,settings,spectrum,media);nodes[item.Id]=node;}else node.Update(item);node.IsVisible=Shown(item,Bounds.Size);node.Opacity=item.Kind=="image"&&item.Opacity>0 ? 1 : item is { Kind: "orb", OrbMode: "image", Asset.Length: > 0 } && item.Opacity>0 ? 1 : item.Opacity;node.RenderTransformOrigin=RelativePoint.Center;var transform=new MatrixTransform(Matrix.CreateScale(!item.IsBackground&&item.FlipX?-1:1,!item.IsBackground&&item.FlipY?-1:1)*Matrix.CreateRotation(item.IsBackground?0:item.Rotation*Math.PI/180));if(node.RenderTransform?.Value!=transform.Value)node.RenderTransform=transform;if(!Children.Contains(node))Children.Insert(index,node);else if(Children.IndexOf(node)!=index)Children.Move(Children.IndexOf(node),index);index++;}RefreshPlayback(Bounds.Size);InvalidateArrange();}
 HashSet<string>? captureIds;
 internal void CaptureSelection(HashSet<string>? ids){
  captureIds=ids;
  foreach(var item in settings.Scene?.Items??[])if(nodes.TryGetValue(item.Id,out var node))node.IsVisible=Shown(item,Bounds.Size);
 }
 bool Shown(SceneItem item,Size size)=>(captureIds==null||captureIds.Contains(item.Id))&&item.Visible&&(!splash||item.IsBackground||
     !SceneGeometry.WorldBounds(item.Bounds(size),item.Rotation).Intersects(DesktopSplash.Area(size,splashMessage)));
 bool splashMessage;
 public void SplashVisibility(bool active,bool message=false){
  if(splash==active&&splashMessage==message)return;splash=active;splashMessage=message;
  foreach(var item in settings.Scene?.Items??[])if(nodes.TryGetValue(item.Id,out var node))node.IsVisible=Shown(item,Bounds.Size);
  RefreshPlayback(Bounds.Size);
 }
 protected override Size ArrangeOverride(Size finalSize){foreach(var item in settings.Scene?.Items??[]){if(nodes.TryGetValue(item.Id,out var node)){node.IsVisible=Shown(item,finalSize);var r=item.Bounds(finalSize);node.Place(r,finalSize);node.Arrange(r);}}counter.Arrange(new Rect(finalSize));RefreshPlayback(finalSize);return finalSize;}
 void RefreshPlayback(Size size)
 {
  var visible=new List<SceneNode>();
  var viewport=editorOverflow ? new Rect(-size.Width,-size.Height,3*size.Width,3*size.Height) : new Rect(size);
  foreach(var item in settings.Scene?.Items??[]){
   if(!nodes.TryGetValue(item.Id,out var node))continue;
   bool visibleForPlayback=node.IsVisible&&item.Opacity>0&&
    (item.Kind=="orb"||size.Width<=0||size.Height<=0||
     SceneGeometry.WorldBounds(item.Bounds(size),item.Rotation).Intersects(viewport));
   node.Suspend(suspended||!visibleForPlayback);
   if(visibleForPlayback)visible.Add(node);
  }
  playbackNodes=visible.ToArray();
 }
 public void Advance(double time)
 {
  if(suspended)return;
  double dt=previous==0?1/60d:Math.Max(0,time-previous);
  previous=time;
  foreach(var node in playbackNodes)node.Advance(time,dt,settings.Paused);
 }
 public void Suspend(bool value)
 {
  if(suspended==value)return;
  suspended=value;
  previous=0;
  RefreshPlayback(Bounds.Size);
 }
 public void SetFrameLimit(double fps,bool independentClock){foreach(var node in nodes.Values)node.View?.SetFrameLimit(fps,independentClock);}
 public void Adapt(double fps){foreach(var node in nodes.Values)node.View?.Adapt(fps);}
 public void Dispose(){foreach(var node in nodes.Values)node.Dispose();nodes.Clear();}
 sealed class Counter(RenderStatistics stats):Control{public override void Render(DrawingContext c){c.Custom(new CountOperation(new Rect(Bounds.Size),stats));}}
 sealed class CountOperation(Rect bounds,RenderStatistics stats):ICustomDrawOperation{public Rect Bounds=>bounds;public bool HitTest(Point p)=>false;public bool Equals(ICustomDrawOperation? o)=>false;public void Dispose(){}public void Render(ImmediateDrawingContext c){var feature=c.TryGetFeature<ISkiaSharpApiLeaseFeature>();if(feature==null)return;using var lease=feature.Lease();if(OperatingSystem.IsWindows()&&!GraphicsBackend.Observed){using var platform=lease.TryLeasePlatformGraphicsApi();GraphicsBackend.Observe(lease.GrContext,platform?.Context.GetType().FullName);}stats.Backend=GraphicsBackend.Description(lease.GrContext!=null);}}
}
public sealed class SceneNode:Decorator,IDisposable {
 SpatialView? spatial;SceneItem item;MediaBackground? mediaBackground;CoverGradient? coverGradient;LyricsVisual? lyricsVisual;internal Settings root;readonly Settings proxy;readonly Spectrum spectrum;readonly MediaService media;ImageFrames? image;AssetVisual? asset;TextBlock? text;Size previousSize;Rect renderFrame;string kind="",assetPath="";Dictionary<string,System.Text.Json.Nodes.JsonNode?>? applied;string profile="",font="";double textTime;bool suspended;readonly TranslateTransform textMove=new();readonly ScaleTransform textScale=new();int[] textCharacters=[];string textSource="";public bool IsAnimatedVisualizer=>kind is "gaia" or "avatar" or "orb" or "spectrum" or "mesh" or "neko" or "aurora" or "stars" or "background";public WallpaperView? View{get;private set;} public long VideoFrames=>mediaBackground?.VideoFrames??0;
 internal bool IsStillImage=>image is {Animated:false};
 internal bool IsAnimatedImage=>image is {Animated:true};
 internal bool IsVideo=>kind=="media"&&mediaBackground?.IsVideo==true;
 internal bool IsWidget=>kind=="widget";
 public SceneNode(SceneItem item,Settings root,Spectrum spectrum,MediaService media){this.item=item;this.root=root;this.spectrum=spectrum;this.media=media;proxy=root.Preview();proxy.Scene=null;ClipToBounds=true;Update(item);}
 IBrush? backdrop;
 Color? baseFill;
 GradientSpec? baseRamp;
 double rampTime;
 public override void Render(DrawingContext context){
  if(baseRamp!=null)backdrop=baseRamp.Brush(baseFill?.ToString()??"#000000",Bounds.Size);
  if(backdrop!=null)context.FillRectangle(backdrop,new Rect(Bounds.Size));
  base.Render(context);
 }
 public void Update(SceneItem next){
  item=next;ClipToBounds=next.Kind!="orb";
  string nextKind=next.IsBackground?(next.BackgroundMode switch{"cover"=>"cover","custom"=>"custom","media"=>"media","desktop"=>"desktop","mesh"=>"mesh","neko"=>"neko","gaia"=>"gaia","aurora"=>"aurora",_=>"stars"}):next.Kind;
  Color? fill=nextKind is "stars" or "mesh" or "neko" or "aurora" &&
      next.Style.GetValueOrDefault("bgbase") is System.Text.Json.Nodes.JsonValue raw &&
      raw.TryGetValue<string>(out var hex) && Color.TryParse(hex,out var parsed) ? parsed : nextKind=="neko" ? Color.Parse("#005DFF") : null;
  var gradient=nextKind is "stars" or "mesh" or "neko" or "aurora"
      ? next.Gradients.GetValueOrDefault("bgbase") : null;
  if(gradient is not {Enabled:true})gradient=null;
  if(baseFill!=fill || baseRamp!=gradient){
      baseFill=fill;baseRamp=gradient;
      backdrop=fill is Color color ? new SolidColorBrush(color) : null;
      InvalidateVisual();
  }
  var revision=nextKind=="avatar"?LocalAvatar.Revision.ToString():next.Asset;
  bool rebuild=(nextKind=="avatar"&&assetPath!=revision)||kind!=nextKind||((next.Kind is "image" or "widget")&&assetPath!=next.Asset);
  if(rebuild){kind=nextKind;assetPath=revision;mediaBackground?.Dispose();mediaBackground=null;coverGradient?.Dispose();coverGradient=null;lyricsVisual=null;spatial?.Dispose();spatial=null;View?.Dispose();image?.Dispose();asset?.Dispose();View=null;image=null;asset=null;text=null;previousSize=default;applied=null;
   if(kind is "gaia" or "avatar"){Child=spatial=new SpatialView(next,kind=="avatar",media,root.Sharing);return;}
   if(kind is "image" or "widget"){try{if(kind=="image"){image=new ImageFrames(next.Asset,asynchronous:true);asset=new AssetVisual(image){ImageOpacity=next.Opacity};}else {
    asset=new AssetVisual(next.Asset,spectrum,media){ImageOpacity=next.Opacity};
   }Child=asset;}catch(Exception e){Child=new TextBlock{Text="No se puede mostrar "+next.Name+"\n"+e.Message,Foreground=Brushes.Orange};}return;}
   if(kind is "media" or "desktop"){mediaBackground=new MediaBackground(kind=="desktop");Child=mediaBackground;}
   if(kind is "cover" or "custom"){coverGradient=new CoverGradient(media,kind=="custom");Child=coverGradient;}
   if(kind=="lyrics"){lyricsVisual=new LyricsVisual();Child=lyricsVisual;}
   if(kind=="text"){text=new TextBlock{TextWrapping=TextWrapping.Wrap,TextAlignment=TextAlignment.Center,VerticalAlignment=Avalonia.Layout.VerticalAlignment.Center,RenderTransformOrigin=RelativePoint.Center,RenderTransform=new TransformGroup{Children=new(){textScale,textMove}}};Child=text;}
  }
  if(spatial!=null){spatial.Item=next;return;}
  if(kind is "image" or "widget"){if(asset!=null)asset.ImageOpacity=next.Opacity;return;}
  if(mediaBackground!=null){mediaBackground.Configure(next);return;}
  if(coverGradient!=null){coverGradient.Brightness=next.CoverBrightness;coverGradient.Speed=next.GradientSpeed;if(kind=="custom")coverGradient.ConfigurePalette(next.Gradients.GetValueOrDefault("color")??new(true));return;}
  if(lyricsVisual!=null){lyricsVisual.Configure(next);return;}
  if(text!=null){if(text.Text!=next.Text){text.Text=next.Text;previousSize=default;}text.Foreground=(next.Gradients.GetValueOrDefault("color")??new()).Brush(next.Color,Bounds.Size);text.TextAlignment=next.TextAlign=="left"?TextAlignment.Left:next.TextAlign=="right"?TextAlignment.Right:TextAlignment.Center;text.FontWeight=next.TextBold?FontWeight.Bold:FontWeight.Normal;text.FontStyle=next.TextItalic?FontStyle.Italic:FontStyle.Normal;previousSize=default;if(font!=next.Font){font=next.Font;text.FontFamily=font=="System"?FontFamily.Default:new FontFamily(font);}Resize(Bounds.Size);return;}
  bool changed=proxy.Gradients.Count!=next.Gradients.Count||next.Gradients.Any(p=>proxy.Gradients.GetValueOrDefault(p.Key)!=p.Value)||applied==null||profile!=root.RenderProfile||font!=next.Font;
  // Compare values without serializing the scene or replacing retained renderers.
  foreach(var pair in root.Values){var value=next.Style.GetValueOrDefault(pair.Key)??pair.Value;if(pair.Key is "sensitivity" or "bass" or "gate" or "smoothing" or "fps" or "unlimitedfps" or "quality")value=pair.Value;if(applied==null||!applied.TryGetValue(pair.Key,out var old)||!System.Text.Json.Nodes.JsonNode.DeepEquals(old,value))changed=true;}
  if(!changed){if(kind is "orb" or "spectrum" or "neko" or "aurora" or "stars" or "mesh")View?.ConfigureSceneVisual(next);return;}
  applied=root.Values.ToDictionary(p=>p.Key,p=>(next.Style.GetValueOrDefault(p.Key)??p.Value)?.DeepClone());foreach(string key in new[]{"sensitivity","bass","gate","smoothing","fps","unlimitedfps","quality"})applied[key]=root.Values[key]?.DeepClone();
  foreach(var pair in applied)if(!EditorWindow.LayoutKeys.Contains(pair.Key))proxy.Values[pair.Key]=pair.Value?.DeepClone();
  proxy.Gradients=next.Gradients.ToDictionary(p=>p.Key,p=>p.Value);font=next.Font;profile=root.RenderProfile;proxy.ClockFont=font;proxy.RenderProfile=profile;proxy.Scene=null;
  foreach(string key in new[]{"sphere","spectrum","card","clockshow","bgshow"})proxy.Values[key]=System.Text.Json.Nodes.JsonValue.Create(false);
  proxy.Values[kind switch{"orb"=>"sphere","spectrum"=>"spectrum","card"=>"card","clock"=>"clockshow",_=>"bgshow"}]=System.Text.Json.Nodes.JsonValue.Create(true);proxy.BackgroundStyle=kind switch{"mesh"=>"Malla","neko"=>"Neko Rain","aurora"=>"Aurora",_=>"Estrellas"};
  if(View==null){View=new WallpaperView(proxy,spectrum,media,transparent:true,cardFillsBounds:kind=="card");Child=View;Resize(Bounds.Size);}else proxy.Save();if(kind is "orb" or "spectrum" or "neko" or "aurora" or "stars" or "mesh")View.ConfigureSceneVisual(next);
 }
 public void Place(Rect nominal,Size viewport){if(item.Kind=="orb"&&View!=null){double radius=Math.Min(nominal.Width,nominal.Height)/2,reach=radius*(1+proxy.N("pulse"))*(1+.38*proxy.N("deformation"))+proxy.N("glow")+4;var clip=new Rect(viewport);if(item.Rotation!=0){var corners=new[]{clip.TopLeft,clip.TopRight,clip.BottomLeft,clip.BottomRight}.Select(p=>SceneGeometry.Rotate(p,nominal.Center,-item.Rotation)).ToArray();clip=new Rect(new Point(corners.Min(p=>p.X),corners.Min(p=>p.Y)),new Point(corners.Max(p=>p.X),corners.Max(p=>p.Y)));}var expanded=new Rect(nominal.Center.X-reach,nominal.Center.Y-reach,reach*2,reach*2).Intersect(clip);if(expanded.Width<1||expanded.Height<1)expanded=new Rect(nominal.X,nominal.Y,1,1);var local=expanded.Translate(new Vector(-nominal.X,-nominal.Y));if(renderFrame!=local||previousSize!=nominal.Size){renderFrame=local;previousSize=nominal.Size;proxy.Values["sphereX"]=System.Text.Json.Nodes.JsonValue.Create((nominal.Width/2-local.X)/local.Width*100);proxy.Values["sphereY"]=System.Text.Json.Nodes.JsonValue.Create((nominal.Height/2-local.Y)/local.Height*100);proxy.Values["radius"]=System.Text.Json.Nodes.JsonValue.Create(radius/local.Height*100);proxy.Save();InvalidateArrange();}}else{renderFrame=new Rect(nominal.Size);Resize(nominal.Size);}}
 protected override Size ArrangeOverride(Size size){if(item.Kind=="orb"&&View!=null){View.Arrange(renderFrame);return size;}return base.ArrangeOverride(size);}
 public void Resize(Size size){if(size.Width<=0||size.Height<=0||size==previousSize)return;previousSize=size;if(text!=null){text.FontSize=item.TextSize>0?item.TextSize:Math.Clamp(size.Height*.65/Math.Max(1,item.Text.Count(c=>c=='\n')+1),8,512);text.Foreground=(item.Gradients.GetValueOrDefault("color")??new()).Brush(item.Color,size);}if(View==null)return;proxy.Values["sphereX"]=System.Text.Json.Nodes.JsonValue.Create(50d);proxy.Values["sphereY"]=System.Text.Json.Nodes.JsonValue.Create(50d);proxy.Values["radius"]=System.Text.Json.Nodes.JsonValue.Create(Math.Min(size.Width,size.Height)/size.Height*50);foreach(string key in new[]{"spectrumX","spectrumY"})proxy.Values[key]=System.Text.Json.Nodes.JsonValue.Create(0d);foreach(string key in new[]{"spectrumWidth","spectrumHeight"})proxy.Values[key]=System.Text.Json.Nodes.JsonValue.Create(100d);proxy.Values["clockX"]=System.Text.Json.Nodes.JsonValue.Create(50d);proxy.Values["clockY"]=System.Text.Json.Nodes.JsonValue.Create(50d);proxy.Values["clocksize"]=System.Text.Json.Nodes.JsonValue.Create(size.Height*.72);proxy.Save();}
 public void Suspend(bool value){suspended=value;mediaBackground?.Suspend(value);asset?.Pause(value);View?.Suspend(value);}
 public void Advance(double time,double dt,bool paused){
  if(!suspended&&!paused)spatial?.Advance(dt,media.VisualAudio(spectrum.Snapshot()));
  if(!paused && !suspended && baseRamp?.IsMoving==true && time-rampTime>=1d/30){
      rampTime=time;InvalidateVisual();
  }
  if(!suspended&&(coverGradient!=null||mediaBackground!=null)){var frame=media.VisualAudio(spectrum.Snapshot());frame=frame with {Beat=frame.OnsetPulse(.5)};coverGradient?.Advance(dt,paused,frame);mediaBackground?.Advance(time,dt,paused,frame);}
  if(lyricsVisual!=null&&!suspended){
   var track=media.Current;
   double elapsed=track.Elapsed;
   lyricsVisual.Advance(media.Lyrics(track,elapsed,time),elapsed,dt,paused);
  }
  if(kind=="text"&&text!=null&&!suspended){if(!paused&&item.Gradients.GetValueOrDefault("color") is {IsMoving:true} gradient)text.Foreground=gradient.Brush(item.Color,Bounds.Size);if(!paused)textTime+=Math.Max(0,dt);if(textSource!=item.Text){textSource=item.Text;textCharacters=System.Globalization.StringInfo.ParseCombiningCharacters(textSource);}var motion=TextMotion.Frame(item.TextAnimation,textTime,item.TextSpeed,item.TextDistance,textCharacters.Length);textMove.X=motion.X;textMove.Y=motion.Y;textScale.ScaleX=textScale.ScaleY=motion.Scale;text.Opacity=motion.Opacity;var value=motion.Characters>=textCharacters.Length?textSource:textSource[..textCharacters[motion.Characters]];if(text.Text!=value)text.Text=value;}proxy.Paused=paused;View?.Advance(time);asset?.Advance(dt,paused);}
 public void Dispose(){spatial?.Dispose();spatial=null;View?.Dispose();image?.Dispose();asset?.Dispose();coverGradient?.Dispose();mediaBackground?.Dispose();}
}
public sealed class AssetVisual:Control,IDisposable {
 readonly ImageFrames? image;readonly HtmlWidget? widget;
 int invalidationPending;
 double imageOpacity=1;
 public double ImageOpacity { get=>imageOpacity; set{if(imageOpacity!=value){imageOpacity=value;InvalidateVisual();}} }
 public AssetVisual(ImageFrames image){this.image=image;image.FrameReady+=FrameReady;}
 void FrameReady(){
  if(Interlocked.Exchange(ref invalidationPending,1)!=0)return;
  Avalonia.Threading.Dispatcher.UIThread.Post(()=>{
   Interlocked.Exchange(ref invalidationPending,0);
   InvalidateVisual();
  },Avalonia.Threading.DispatcherPriority.Render);
 }
 public AssetVisual(string path,Spectrum spectrum,MediaService? media=null){widget=new HtmlWidget(path,spectrum,media);widget.Changed+=()=>Avalonia.Threading.Dispatcher.UIThread.Post(InvalidateVisual);}
 public void Pause(bool value){widget?.Tick(value);}
 public void Advance(double dt,bool paused){image?.Update(dt,paused);widget?.Resize(Bounds.Size);widget?.Tick(paused);}
 public override void Render(DrawingContext c){if(image!=null)c.Custom(new ImageOperation(image,new Rect(Bounds.Size),ImageOpacity));else if(widget?.Image is{} frame){using var opacity=c.PushOpacity(ImageOpacity);c.DrawImage(frame,new Rect(frame.Size),new Rect(Bounds.Size));}else{c.DrawRectangle(new SolidColorBrush(Color.Parse("#88262b35")),null,new Rect(Bounds.Size));var label=new FormattedText(widget?.Status??"Cargando…",System.Globalization.CultureInfo.CurrentCulture,FlowDirection.LeftToRight,Typeface.Default,14,Brushes.White);c.DrawText(label,new Point(8,8));}}
 public void Dispose(){if(image!=null)image.FrameReady-=FrameReady;widget?.Dispose();}
 sealed class ImageOperation(ImageFrames image,Rect bounds,double opacity):ICustomDrawOperation {public Rect Bounds=>bounds;public bool HitTest(Point p)=>false;public bool Equals(ICustomDrawOperation? o)=>false;public void Dispose(){}public void Render(ImmediateDrawingContext c){var feature=c.TryGetFeature<ISkiaSharpApiLeaseFeature>();if(feature==null)return;using var lease=feature.Lease();using var paint=new SkiaSharp.SKPaint{Color=SkiaSharp.SKColors.White.WithAlpha((byte)Math.Round(Math.Clamp(opacity,0,1)*255))};image.Draw(lease.SkCanvas,new(0,0,(float)bounds.Width,(float)bounds.Height),paint:paint,context:lease.GrContext);}}
}
