using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
namespace WirePulse;

/// Media is independent of visualization geometry: selecting a draw engine never removes the background.
public sealed class BackdropMedia:Panel,IDisposable {
 readonly Settings? settings;ImageFrames? image;ImageLayer? imageLayer;IDisposable? video;Action<double,bool>? advanceVideo;string source="";double previous;bool suspended;Func<string>? videoStatus;Func<long>? videoFrames;internal bool HasVideo=>video!=null;public long VideoFrames=>videoFrames?.Invoke()??0;string status="Sin archivo de fondo";public string Status=>videoStatus?.Invoke()??status;public bool Animated=>image?.Animated==true||video!=null;
 public BackdropMedia(Settings settings,bool enabled=true){this.settings=settings;ClipToBounds=true;if(enabled)Refresh();}
 public BackdropMedia(){ClipToBounds=true;}
 public static bool IsVideo(string path)=>new[]{".mp4",".m4v",".mov",".wmv",".avi",".webm",".mkv"}.Contains(Path.GetExtension(path).ToLowerInvariant());
 public void Refresh(){if(settings!=null)SetSource(settings.Text("backgroundimage"));}
 public void SetSource(string next){if(next==source)return;source=next;Children.Clear();image?.Dispose();video?.Dispose();image=null;video=null;imageLayer=null;advanceVideo=null;videoStatus=null;videoFrames=null;previous=0;if(string.IsNullOrWhiteSpace(next)){status="Sin archivo de fondo";return;}try{if(IsVideo(next)){
#if WINDOWS
 // Only an explicitly configured local directory. Never search the layout, CWD or PATH.
 var tools=Environment.GetEnvironmentVariable("WIREPULSE_FFMPEG_DIR") ?? "";
 if(Path.GetExtension(next).Equals(".mov",StringComparison.OrdinalIgnoreCase)
    && Path.IsPathFullyQualified(tools) && !tools.StartsWith(@"\\") && !tools.StartsWith("//")
    && DriveInfo.GetDrives().Any(d=>d.DriveType==DriveType.Fixed && string.Equals(d.Name,Path.GetPathRoot(tools),StringComparison.OrdinalIgnoreCase))
    && File.Exists(Path.Combine(tools,"ffmpeg.exe")) && File.Exists(Path.Combine(tools,"ffprobe.exe"))){
  var ffmpeg=Path.Combine(tools,"ffmpeg.exe");
  var ffprobe=Path.Combine(tools,"ffprobe.exe");
  UseFfmpeg(next,ffmpeg,ffprobe);
 }else{
  var player=new NativeVideoControl(next);video=player;advanceVideo=player.Advance;videoStatus=()=>player.Status;videoFrames=()=>player.DecodedFrames;Children.Add(player);status="Vídeo · Media Foundation · sin audio";
 }
#else
 UseFfmpeg(next,"ffmpeg","ffprobe");
#endif
 }else{image=new ImageFrames(next,asynchronous:true);imageLayer=new ImageLayer(image);Children.Add(imageLayer);status=image.Animated?"GIF animado":"Imagen";}}catch(Exception e){status="No se pudo cargar el fondo: "+e.Message;}InvalidateVisual();}
 void UseFfmpeg(string path,string decoder,string probe){
  var player=new FfmpegVideoControl(path,decoder,probe);
  video=player;
  advanceVideo=player.Advance;
  videoStatus=()=>player.Status;
  videoFrames=()=>player.DecodedFrames;
  Children.Add(player);
 }
 public void Suspend(bool value){suspended=value;advanceVideo?.Invoke(System.Diagnostics.Stopwatch.GetTimestamp()/(double)System.Diagnostics.Stopwatch.Frequency,value||settings?.Paused==true);}
 public void Advance(double seconds,bool paused){paused|=suspended;Refresh();double dt=previous==0?0:Math.Clamp(seconds-previous,0,.2);previous=seconds;image?.Update(dt,paused);advanceVideo?.Invoke(seconds,paused);}
 public void Dispose(){image?.Dispose();video?.Dispose();image=null;video=null;}
 sealed class ImageLayer:Control{readonly ImageFrames image;public ImageLayer(ImageFrames image){this.image=image;image.FrameReady+=Ready;}void Ready()=>Avalonia.Threading.Dispatcher.UIThread.Post(InvalidateVisual);protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e){if(!WallpaperView.MovingScene)image.FrameReady-=Ready;base.OnDetachedFromVisualTree(e);}public override void Render(DrawingContext c){c.Custom(new DrawImage(image,new Rect(Bounds.Size)));}}
 sealed class DrawImage(ImageFrames image,Rect bounds):ICustomDrawOperation{public Rect Bounds=>bounds;public bool HitTest(Point p)=>false;public bool Equals(ICustomDrawOperation? o)=>false;public void Dispose(){}public void Render(ImmediateDrawingContext c){using var lease=c.TryGetFeature<ISkiaSharpApiLeaseFeature>()?.Lease();if(lease!=null)image.Draw(lease.SkCanvas,new(0,0,(float)bounds.Width,(float)bounds.Height),cover:true);}}
}
