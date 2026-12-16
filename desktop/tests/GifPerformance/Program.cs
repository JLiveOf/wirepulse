using SkiaSharp;
using WirePulse;
using System.Diagnostics;
if(args.Contains("--still")){
 var dir=Directory.CreateTempSubdirectory("hibiki-");
 var paths=Enumerable.Range(0,4).Select(i=>Path.Combine(dir.FullName,i+".png")).ToArray();
 try{
  using(var src=new SKBitmap(3840,2160)){
   src.Erase(SKColors.CadetBlue);
   using var data=src.Encode(SKEncodedImageFormat.Png,100);
   foreach(string path in paths)File.WriteAllBytes(path,data.ToArray());
  }
  using var process=Process.GetCurrentProcess();
  long Private(){process.Refresh();return process.PrivateMemorySize64;}
  using var surface=new SKBitmap(3840,2160);
  using var target=new SKCanvas(surface);
  target.Clear(SKColors.Transparent);
  using(var warm=new ImageFrames(paths[0]))warm.Draw(target,new(0,0,3840,2160));
  long initial=Private();
  var photos=paths.Select(path=>new ImageFrames(path)).ToArray();
  long loaded=Private();
  var clones=paths.Select(path=>new ImageFrames(path)).ToArray();
  long duplicated=Private();
  foreach(var photo in photos)photo.Dispose();
  foreach(var clone in clones){
   target.Clear(SKColors.Transparent);
   clone.Draw(target,new(0,0,3840,2160));
   if(clone.CacheHits!=1 || surface.GetPixel(1920,1080)!=SKColors.CadetBlue)throw new Exception("Invalid shared pixels");
   clone.Dispose();
  }
  Console.WriteLine($"4x4K private delta MiB={(loaded-initial)/1048576d:F2} duplicate={(duplicated-loaded)/1048576d:F2} released={(Private()-initial)/1048576d:F2}");
 }finally{dir.Delete(true);}
 return;
}
if(args.Contains("--release")){
 string path=Path.Combine(AppContext.BaseDirectory,"dependent.gif");
 long before=ImageFrames.CachedFrameBytes;
 for(int cycle=0;cycle<5;cycle++){
  using(var a=new ImageFrames(path)){
   for(int i=1;i<100;i++)a.Update(.040001,false);
   if(a.DecodedFrames!=100)throw new Exception("incomplete fixture");
   using var b=new ImageFrames(path);
   b.Update(.201,false);
   a.Dispose();
   b.Update(.040001,false);
   if(b.DecodedFrames!=0||b.CacheHits!=3)throw new Exception("lost cached animation");
  }
  if(ImageFrames.CachedFrameBytes!=before)throw new Exception("retained GIF budget");
 }
 Console.WriteLine("PASS 5 full cache lifecycles and independent playback after decoder release");
 return;
}
string fixture=Path.Combine(AppContext.BaseDirectory,"dependent.gif");using var codec=SKCodec.Create(fixture);using var legacy=new SKBitmap(codec.Info);using var actual=new SKBitmap(codec.Info);using var canvas=new SKCanvas(actual);using var frames=new ImageFrames(fixture);int count=codec.FrameCount;double oldMs=0;long start;
for(int loop=0;loop<3;loop++)for(int i=0;i<count;i++){
 start=Stopwatch.GetTimestamp();var result=codec.GetPixels(legacy.Info,legacy.GetPixels(),new SKCodecOptions(i));oldMs+=Stopwatch.GetElapsedTime(start).TotalMilliseconds;if(result!=SKCodecResult.Success)throw new Exception("Fixture decode failed");
 if(loop!=0||i!=0)frames.Update(.040001,false);canvas.Clear(SKColors.Transparent);frames.Draw(canvas,new SKRect(0,0,640,360));
 // Compare complete output, including delta frames across loops, against the original decoder.
 for(int y=0;y<360;y++)for(int x=0;x<640;x++){var a=legacy.GetPixel(x,y);var b=actual.GetPixel(x,y);if(a!=b)throw new Exception($"GIF differs loop={loop} frame={i} at {x},{y}: {a} != {b}");}
}
if(frames.CacheHits==0)throw new Exception("Animation did not reuse cached frames");Console.WriteLine($"PASS {count*3} full GIF frame comparisons; old decode {oldMs:F1} ms; new decode {frames.DecodeMilliseconds:F1} ms; decoded={frames.DecodedFrames}; cache hits={frames.CacheHits}");
using var asyncFrames=new ImageFrames(fixture,asynchronous:true);var watch=Stopwatch.StartNew();for(int i=0;i<200;i++)asyncFrames.Update(.04,false);watch.Stop();if(watch.Elapsed.TotalMilliseconds>100)throw new Exception("UI update blocked on animated decoding");await Task.Delay(300);using var output=new SKBitmap(640,360);using var draw=new SKCanvas(output);asyncFrames.Draw(draw,new(0,0,640,360));if(asyncFrames.DecodedFrames+asyncFrames.CacheHits==0)throw new Exception("Background decoder did not complete");Console.WriteLine($"PASS asynchronous UI submission: {watch.Elapsed.TotalMilliseconds:F2} ms for 200 updates; pause, resume and disposal bounded");

// Invalid timestamps must not poison the animation clock or prevent later valid frames.
using var timing=new ImageFrames(fixture);using var timingBitmap=new SKBitmap(640,360);using var timingCanvas=new SKCanvas(timingBitmap);
void ExpectFrame(int frame){codec.GetPixels(legacy.Info,legacy.GetPixels(),new SKCodecOptions(frame));timingCanvas.Clear(SKColors.Transparent);timing.Draw(timingCanvas,new(0,0,640,360));for(int y=0;y<360;y++)for(int x=0;x<640;x++)if(legacy.GetPixel(x,y)!=timingBitmap.GetPixel(x,y))throw new Exception($"Invalid elapsed time corrupted GIF frame {frame}");}
foreach(var dt in new[]{double.NaN,double.PositiveInfinity,double.NegativeInfinity,-1d}){timing.Update(dt,false);ExpectFrame(0);}
timing.Update(.040001,false);ExpectFrame(1);timing.Update(double.MaxValue,true);ExpectFrame(1);timing.Update(double.MaxValue,false);timing.Update(.04,false);
Console.WriteLine("PASS nonfinite/negative timestamps, paused clock and finite clock overflow");

using var baseline=new SKBitmap(640,360);using var referenceCanvas=new SKCanvas(baseline);using(var reference=new ImageFrames(fixture)){reference.Update(1.731,false);reference.Draw(referenceCanvas,new(0,0,640,360));}
foreach(int fps in new[]{60,75,165,240}){using var animation=new ImageFrames(fixture);for(int i=0;i<fps;i++)animation.Update(1.731/fps,false);using var image=new SKBitmap(640,360);using var c=new SKCanvas(image);animation.Draw(c,new(0,0,640,360));if(!baseline.Bytes.AsSpan().SequenceEqual(image.Bytes))throw new Exception("GIF speed depends on refresh rate: "+fps);}
Console.WriteLine("PASS GIF wall-clock equivalence at 60/75/165/240 FPS");
const int simultaneousGifs=15;
var animations=Enumerable.Range(0,simultaneousGifs).Select(_=>new ImageFrames(fixture,asynchronous:true)).ToArray();
try{
 const int framesPerSecond=25,seconds=3;
 var clock=Stopwatch.StartNew();
 for(int i=0;i<framesPerSecond*seconds;i++){
  foreach(var animation in animations)animation.Update(1d/framesPerSecond,false);
  var remaining=TimeSpan.FromSeconds((i+1d)/framesPerSecond)-clock.Elapsed;
  if(remaining>TimeSpan.Zero)await Task.Delay(remaining);
 }
 using var expected=new ImageFrames(fixture);expected.Update(seconds,false);
 using var expectedBitmap=new SKBitmap(640,360);using(var expectedCanvas=new SKCanvas(expectedBitmap))expected.Draw(expectedCanvas,new(0,0,640,360));
 bool AtExpectedFrame(ImageFrames animation){using var bitmap=new SKBitmap(640,360);using(var target=new SKCanvas(bitmap))animation.Draw(target,new(0,0,640,360));return expectedBitmap.Bytes.AsSpan().SequenceEqual(bitmap.Bytes);}
 var deadline=Stopwatch.StartNew();
 while(animations.Any(x=>x.DecodedFrames+x.CacheHits<2 || !AtExpectedFrame(x)) && deadline.Elapsed<TimeSpan.FromSeconds(2))await Task.Delay(20);
 if(animations.Any(x=>x.DecodedFrames+x.CacheHits<2 || !AtExpectedFrame(x)))throw new Exception("Some of the 15 concurrent GIFs stalled or lost normal playback timing");
 Console.WriteLine($"PASS {simultaneousGifs} GIFs at {framesPerSecond} FPS for {seconds} s: each advanced at normal playback speed");
}finally{foreach(var animation in animations)animation.Dispose();}

using var sharedA = new ImageFrames(fixture);
using var sharedB = new ImageFrames(fixture);
sharedA.Update(.040001, false);
sharedB.Update(.080001, false);
using var sharedBitmap = new SKBitmap(640, 360);
using var sharedCanvas = new SKCanvas(sharedBitmap);
void ExpectSharedFrame(ImageFrames cursor, int expected)
{
 codec.GetPixels(legacy.Info, legacy.GetPixels(), new SKCodecOptions(expected));
 sharedCanvas.Clear(SKColors.Transparent);
 cursor.Draw(sharedCanvas, new(0,0,640,360));
 for(int y=0;y<360;y++)for(int x=0;x<640;x++)
  if (legacy.GetPixel(x,y)!=sharedBitmap.GetPixel(x,y)) throw new Exception($"GIF cursor lost its own frame {expected}");
}
ExpectSharedFrame(sharedA, 1);
ExpectSharedFrame(sharedB, 2);
sharedA.Update(.04, true);
sharedB.Update(.040001, false);
ExpectSharedFrame(sharedA, 1);
ExpectSharedFrame(sharedB, 3);
if(sharedA.CacheHits==0||sharedB.CacheHits==0) throw new Exception("GIFs did not reuse the existing decoded frames");
sharedA.Dispose();
ExpectSharedFrame(sharedB, 3);
