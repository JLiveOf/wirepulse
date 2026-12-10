using SkiaSharp;
using System.Diagnostics;
namespace WirePulse;

/// One sequential decoder per animation, immutable reusable frames, bounded shared cache budget.
/// The UI never waits for animated decoding; it keeps the last complete frame when decoding is late.
public sealed class ImageFrames:IDisposable {
 // Three animated desktop objects can otherwise evict each other's decoded
 // loops and contend for only two workers on every repeat.
 const long PerImageBudget=128L*1024*1024,GlobalBudget=384L*1024*1024;
 static long cachedBytes;static readonly SemaphoreSlim workers=new(Math.Clamp(Environment.ProcessorCount/4,1,4));
 readonly SKCodec codec;readonly SKBitmap bitmap;readonly SKCodecFrameInfo[] frames;readonly long[] ends;readonly SKImage?[] cache;readonly object gate=new(),decodeGate=new();readonly bool asynchronous;
 SKImage? image,displayImage;int displayWidth,displayHeight;int front=-1,decoded=-1,wanted,working;double clock;bool disposed;long reserved;
 public int Width{get;}public int Height{get;}public bool Animated=>frames.Length>1;public long DecodedFrames{get;private set;}public long CacheHits{get;private set;}public double DecodeMilliseconds{get;private set;}public event Action? FrameReady;
 public ImageFrames(string path,bool asynchronous=false){this.asynchronous=asynchronous;codec=SKCodec.Create(path)??throw new InvalidDataException("No se puede abrir esta imagen.");Width=codec.Info.Width;Height=codec.Info.Height;if(Width>8192||Height>8192||(long)Width*Height>32_000_000){codec.Dispose();throw new InvalidDataException("La imagen es demasiado grande para animarla.");}bitmap=new SKBitmap(new SKImageInfo(Width,Height,SKColorType.Bgra8888,SKAlphaType.Premul));frames=codec.FrameInfo;ends=new long[Math.Max(1,frames.Length)];cache=new SKImage?[ends.Length];long total=0;for(int i=0;i<ends.Length;i++){total+=Animated?Math.Clamp(frames[i].Duration,20,60000):1000;ends[i]=total;}Update(0,false);}
 // Resize static scene images once off the UI/render threads. Large source photos
 // otherwise reach the GPU at full resolution even for small desktop objects.
 public void SetDisplaySize(double pixelsWide,double pixelsHigh)
 {
  if(!asynchronous||Animated||!double.IsFinite(pixelsWide)||!double.IsFinite(pixelsHigh)||
     pixelsWide<=0||pixelsHigh<=0)return;
  double ratio=Math.Min(1,Math.Max(pixelsWide/Width,pixelsHigh/Height));
  int w=Math.Min(Width,(int)Math.Ceiling(Width*ratio/64)*64);
  int h=Math.Min(Height,(int)Math.Ceiling(Height*ratio/64)*64);
  lock(gate){
   if(disposed||(w==displayWidth&&h==displayHeight))return;
   displayWidth=w;displayHeight=h;
  }
  Update(0,true);
 }

 public void Update(double dt,bool paused)
 {
  int next;
  lock(gate){
   if(disposed)return;
   if(!paused&&double.IsFinite(dt)&&dt>0)clock=(clock+(dt%(ends[^1]/1000d)))%(ends[^1]/1000d);
   double time=clock*1000%ends[^1];
   next=Array.BinarySearch(ends,(long)time+1);
   if(next<0)next=~next;
   wanted=next;
   if(next==front&&!NeedsDisplayImage())return;
  }
  if(!asynchronous){Decode(next);return;}
  if(Interlocked.CompareExchange(ref working,1,0)==0)_=Task.Run(Work);
 }

 bool NeedsDisplayImage() => !Animated&&displayWidth>0&&
  (displayWidth<Width||displayHeight<Height)&&
  (displayImage?.Width!=displayWidth||displayImage?.Height!=displayHeight);

 async Task Work()
 {
  await workers.WaitAsync().ConfigureAwait(false);
  try{
   if(!Animated){
    bool decode;
    lock(gate){if(disposed)return;decode=front<0;}
    if(decode)Decode(0);
    PrepareDisplayImage();
    return;
   }
   while(true){
    int next;
    lock(gate){if(disposed||wanted==front)return;next=wanted;}
    Decode(next);
    lock(gate){if(disposed||next==wanted)return;}
   }
  }catch(Exception){/* Malformed images retain the last valid frame. */}
  finally{workers.Release();Interlocked.Exchange(ref working,0);}
 }

 void PrepareDisplayImage()
 {
  bool notify=false;
  lock(decodeGate){
   SKImage source;
   int w,h;
   lock(gate){
    if(disposed||image==null||!NeedsDisplayImage())return;
    source=image;w=displayWidth;h=displayHeight;
   }
   using var surface=SKSurface.Create(new SKImageInfo(w,h,SKColorType.Bgra8888,SKAlphaType.Premul));
   if(surface==null)return;
   surface.Canvas.Clear(SKColors.Transparent);
   surface.Canvas.DrawImage(source,new SKRect(0,0,w,h),ImageSampling);
   var prepared=surface.Snapshot();
   lock(gate){
    if(disposed||w!=displayWidth||h!=displayHeight)prepared.Dispose();
    else{
     displayImage?.Dispose();
     displayImage=prepared;
     notify=true;
    }
   }
  }
  if(notify)FrameReady?.Invoke();
 }
 bool Reserve(long bytes){if(reserved+bytes>PerImageBudget)return false;while(true){long current=Interlocked.Read(ref cachedBytes);if(current+bytes>GlobalBudget)return false;if(Interlocked.CompareExchange(ref cachedBytes,current+bytes,current)==current){reserved+=bytes;return true;}}}
 void Decode(int next){bool notify=false;lock(decodeGate){lock(gate){if(disposed)return;if(cache[next] is{} hit){CacheHits++;Install(hit,next);notify=true;}}
   if(!notify){long start=Stopwatch.GetTimestamp();int prior=Animated&&decoded>=0&&decoded<next&&decoded>=frames[next].RequiredFrame?decoded:-1;var result=codec.GetPixels(bitmap.Info,bitmap.GetPixels(),new SKCodecOptions(next,prior));if(result is not(SKCodecResult.Success or SKCodecResult.IncompleteInput))return;bitmap.NotifyPixelsChanged();var replacement=SKImage.FromBitmap(bitmap);decoded=next;DecodedFrames++;DecodeMilliseconds+=Stopwatch.GetElapsedTime(start).TotalMilliseconds;lock(gate){if(disposed){replacement.Dispose();return;}if(Animated&&Reserve((long)Width*Height*4))cache[next]=replacement;Install(replacement,next);notify=true;}}
  }if(notify)FrameReady?.Invoke();
 }
 void Install(SKImage replacement,int frame){var old=image;bool retained=front>=0&&ReferenceEquals(cache[front],old);image=replacement;front=frame;if(old!=null&&!retained&&!ReferenceEquals(old,replacement))old.Dispose();}
 static readonly SKSamplingOptions ImageSampling = new(SKFilterMode.Linear, SKMipmapMode.Linear);

 public void Draw(SKCanvas canvas, SKRect bounds, bool cover = false, SKPaint? paint = null)
 {
  lock (gate)
  {
   if (image == null || disposed) return;
   var drawing = displayWidth < Width || displayHeight < Height ? displayImage ?? image : image;
   if (!cover)
   {
    canvas.DrawImage(drawing, bounds, ImageSampling, paint);
    return;
   }

   float scale = Math.Max(bounds.Width / drawing.Width, bounds.Height / drawing.Height);
   float width = bounds.Width / scale, height = bounds.Height / scale;
   var source = new SKRect((drawing.Width - width) / 2, (drawing.Height - height) / 2,
       (drawing.Width + width) / 2, (drawing.Height + height) / 2);
   canvas.DrawImage(drawing, source, bounds, ImageSampling, paint);
  }
 }
 public void Dispose(){lock(decodeGate)lock(gate){if(disposed)return;disposed=true;if(front>=0&&!ReferenceEquals(cache[front],image))image?.Dispose();foreach(var entry in cache)entry?.Dispose();displayImage?.Dispose();displayImage=null;image=null;bitmap.Dispose();codec.Dispose();Interlocked.Add(ref cachedBytes,-reserved);reserved=0;}}
}
