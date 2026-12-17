using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using System.Diagnostics;
using System.Text.Json;
namespace WirePulse;

public sealed class HtmlWidget:IDisposable {
 readonly Spectrum spectrum;readonly MediaService? media;bool paused;double lastAudio;readonly IWidgetBrowser? browser;readonly DispatcherTimer timer;bool busy,disposed;Size size=new(400,240);byte[]? lastSnapshot;
 static long reusedSnapshots;
 internal static long ReusedSnapshots => Interlocked.Read(ref reusedSnapshots);
 public Bitmap? Image{get;private set;}public string Status{get;private set;}="Cargando widget…";public event Action? Changed;
 public HtmlWidget(string path,Spectrum spectrum,MediaService? media=null,bool avatar=false){this.spectrum=spectrum;this.media=media;try{if(!File.Exists(path))throw new FileNotFoundException("No se encuentra el widget.");
#if WINDOWS
 browser=new WindowsWidgetBrowser(path,avatar);
#else
 if(OperatingSystem.IsLinux())browser=new GtkWidgetBrowser(path);
#endif
 if(browser==null)Status="Motor de widgets no disponible.";
 }catch(Exception e){Status=e.Message;}timer=new DispatcherTimer(TimeSpan.FromMilliseconds(100),DispatcherPriority.Background,async(_,_)=>await Capture());
#if WINDOWS
 if(browser is WindowsWidgetBrowser { IsScene:true })timer.Interval=TimeSpan.FromMilliseconds(33);
#endif
 timer.Start();}
 public void Resize(Size value){size=new(Math.Clamp(value.Width,16,1920),Math.Clamp(value.Height,16,1080));}
 public void Tick(bool pause){if(disposed)return;bool changed=paused!=pause;paused=pause;if(changed){
#if WINDOWS
 if(browser is WindowsWidgetBrowser { IsScene:true } scene)scene.PauseScene(paused);
#endif
 if(paused)timer.Stop();else timer.Start();}double now=Stopwatch.GetTimestamp()/(double)Stopwatch.Frequency;if(!changed&&(paused||now-lastAudio<.1))return;lastAudio=now;if(browser!=null){var s=spectrum.Snapshot();if(media!=null)s=media.VisualAudio(s);var data=JsonSerializer.Serialize(new{bands=paused?new double[64]:s.Bands,beat=paused?0:s.Beat,bpm=s.Bpm,playing=!paused&&s.Age<.5});browser.Audio(data);}}
 async Task Capture()
 {
  if(disposed||paused||busy||browser==null)return;
  busy=true;
  try {
#if WINDOWS
   if(browser is WindowsWidgetBrowser { IsScene:true } scene){
    await scene.Configure((int)size.Width,(int)size.Height,Present);
    return;
   }
#endif
   var bytes=await browser.Snapshot((int)size.Width,(int)size.Height);
   if(disposed||paused||bytes is not {Length:>0})return;
   if(lastSnapshot!=null && bytes.AsSpan().SequenceEqual(lastSnapshot)) {
    Interlocked.Increment(ref reusedSnapshots);
    if(Status!="Widget HTML"){Status="Widget HTML";Changed?.Invoke();}
    return;
   }
   using var stream=new MemoryStream(bytes);
   var next=new Bitmap(stream);
   var old=Image;
   Image=next;
   lastSnapshot=bytes;
   Status="Widget HTML";
   Changed?.Invoke();
   old?.Dispose();
  } catch(Exception e) {
   if(!disposed && Status!=e.Message){Status=e.Message;Changed?.Invoke();}
  } finally {busy=false;}
 }
#if WINDOWS
 unsafe void Present(IntPtr source,int width,int height){
  if(disposed||paused)return;
  if(Image is not WriteableBitmap frame||frame.PixelSize!=new PixelSize(width,height)){
   Image?.Dispose();
   Image=frame=new WriteableBitmap(new PixelSize(width,height),new Vector(96,96),Avalonia.Platform.PixelFormat.Rgba8888,Avalonia.Platform.AlphaFormat.Premul);
  }
  using(var target=frame.Lock()){
   int stride=width*4;
   for(int y=0;y<height;y++)
    Buffer.MemoryCopy((byte*)source+(height-1-y)*stride,(byte*)target.Address+y*target.RowBytes,target.RowBytes,stride);
  }
  Changed?.Invoke();
 }
#endif
 public void Dispose(){disposed=true;timer.Stop();browser?.Dispose();lastSnapshot=null;Image?.Dispose();}
}
public interface IWidgetBrowser:IDisposable{Task<byte[]?> Snapshot(int width,int height);void Audio(string json);}
