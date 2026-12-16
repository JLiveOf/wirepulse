using SkiaSharp;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media.Imaging;
using Avalonia.Skia;
using System.Diagnostics;
using System.Text.Json;
using WirePulse;
if(args.Contains("--lyrics")){LyricsLab.Run(args.Contains("--legacy-cadence"));return;}
AppBuilder.Configure<App>().UseHeadless(new AvaloniaHeadlessPlatformOptions{UseHeadlessDrawing=false}).UseSkia().WithInterFont().SetupWithoutStarting();
if(args.Contains("--backgrounds")){
 foreach(var style in new[]{"Neko Rain","Aurora","Estrellas","Malla"}){
  using var renderer=new SpaceBackground();
  using var bitmap=new SKBitmap(960,540);
  using var canvas=new SKCanvas(bitmap);
  var o=new SpaceOptions(true,style,30,80,40,120,2,true,.8,1,SKColors.White);
  byte[] Frame(bool pause){
   canvas.Clear(SKColors.Transparent);
   renderer.Draw(canvas,960,540,.1,.05,o,0,120,pause,false,false);
   return bitmap.Bytes;
  }
  var first=Frame(false);
  if(!first.Any(x=>x!=0)||!first.SequenceEqual(Frame(true))||first.SequenceEqual(Frame(false)))
   throw new Exception("Invalid animation: "+style);
  Console.WriteLine("PASS visible, pause, advance: "+style);
 }
 return;
}
if(args.Contains("--lyrics-render")){LyricsRenderLab.Run(args.Contains("--legacy-cadence"));return;}
// Exercise the counted C ABI on every native platform, even on CI without a physical GPU.
if(!SkiaLines.Available)throw new Exception("Native Skia line batching export could not be loaded");
using(var surface=SkiaSharp.SKSurface.Create(new SkiaSharp.SKImageInfo(32,32))){surface.Canvas.Clear(SkiaSharp.SKColors.Transparent);using var paint=new SkiaSharp.SKPaint{Color=SkiaSharp.SKColors.White,StrokeWidth=2};using var path=new SkiaSharp.SKPath();SkiaLines.Draw(surface.Canvas,new[]{new SkiaSharp.SKPoint(4,8),new SkiaSharp.SKPoint(24,8),new SkiaSharp.SKPoint(4,20),new SkiaSharp.SKPoint(24,20)},2,paint,path);using var image=surface.Snapshot();using var pixels=SkiaSharp.SKBitmap.FromImage(image);if(pixels.GetPixel(10,8).Alpha==0||pixels.GetPixel(10,20).Alpha!=0)throw new Exception("Native line batch ignored its count");}
Console.WriteLine("PASS native Skia batch ABI draws only the visible buffer portion");
// Resolution changes must affect only the visualization surface, with the renderer retained.
using(var painter=new VisualizerPainter())using(var target=SkiaSharp.SKSurface.Create(new SkiaSharp.SKImageInfo(640,360))){var settings=new Settings("resolution-test"){RenderProfile="Calidad"};settings.Values["sphereX"]=System.Text.Json.Nodes.JsonValue.Create(50d);settings.Values["sphereY"]=System.Text.Json.Nodes.JsonValue.Create(50d);settings.Values["bgshow"]=System.Text.Json.Nodes.JsonValue.Create(false);settings.Values["spectrum"]=System.Text.Json.Nodes.JsonValue.Create(false);foreach(double quality in new[]{.5,.75,1,1.25,1.5,.5}){target.Canvas.Clear(SkiaSharp.SKColors.Transparent);painter.DrawScaled(target.Canvas,640,360,VisualizerOptions.Read(settings) with{Quality=quality},new Spectrum().Snapshot(),false,null);using var image=target.Snapshot();using var pixels=SkiaSharp.SKBitmap.FromImage(image);int visible=0;foreach(var pixel in pixels.Pixels)if(pixel.Alpha>0)visible++;if(visible<100)throw new Exception("Resolution change removed visualization: "+quality);}if(painter.Statistics.Frames!=6)throw new Exception("Resolution edits recreated the renderer");}
Console.WriteLine("PASS 0.5–1.5x visualization resolution changes retain renderer and visible output");
var results=new List<object>();
bool paired=args.Contains("--paired");
foreach(var (width,height,centered) in new[]{(1920,1080,false),(1440,900,false),(3840,2160,false),(1920,1080,true)})foreach(string mode in new[]{"legacy","optimized","light","stars","mesh"}){
 if(paired && (width!=1920 || centered || mode is "legacy" or "light"))continue;
 if((mode=="stars"||mode=="mesh")&&(width!=1920||centered))continue;
 var settings=new Settings("benchmark-unused");settings.Values["bgshow"]=System.Text.Json.Nodes.JsonValue.Create(mode=="stars"||mode=="mesh");settings.Values["clockshow"]=System.Text.Json.Nodes.JsonValue.Create(mode=="stars"||mode=="mesh");settings.BackgroundStyle=mode=="mesh"?"Malla":"Estrellas";settings.Values["rotation"]=System.Text.Json.Nodes.JsonValue.Create(0d);settings.Values["deformation"]=System.Text.Json.Nodes.JsonValue.Create(0d);settings.Values["pulse"]=System.Text.Json.Nodes.JsonValue.Create(0d);settings.RenderProfile=mode=="light"?"Ligero":"Calidad";if(centered){settings.Values["sphereX"]=System.Text.Json.Nodes.JsonValue.Create(50d);settings.Values["sphereY"]=System.Text.Json.Nodes.JsonValue.Create(50d);}var spectrum=new Spectrum();var media=new MediaService(settings);
 var pcm=Enumerable.Range(0,24000).Select(i=>(float)(.4*Math.Sin(2*Math.PI*110*i/48000)+.15*Math.Sin(2*Math.PI*1000*i/48000))).ToArray();spectrum.Push(pcm,pcm.Length,1,48000);
 Control view=mode=="legacy"?new LegacyWallpaperView(settings,spectrum,media):new WallpaperView(settings,spectrum,media);view.Measure(new Size(width,height));view.Arrange(new Rect(0,0,width,height));
 using var bitmap=new RenderTargetBitmap(new PixelSize(width,height));for(int i=0;i<12;i++){spectrum.Push(pcm,pcm.Length,1,48000);if(view is WallpaperView v)v.Advance(i/165d);view.InvalidateVisual();bitmap.Render(view);}
 GC.Collect();long allocated=0;double elapsed=0;int count=paired?240:80;
 var timings=new double[count];
 using var proc=Process.GetCurrentProcess();
 var cpu=proc.TotalProcessorTime;
 long epoch=Stopwatch.GetTimestamp();
 for(int i=0;i<count;i++){spectrum.Push(pcm,pcm.Length,1,48000);long before=GC.GetAllocatedBytesForCurrentThread(),start=Stopwatch.GetTimestamp();if(view is WallpaperView v)v.Advance((i+12)/165d);view.InvalidateVisual();bitmap.Render(view);timings[i]=Stopwatch.GetElapsedTime(start).TotalMilliseconds;elapsed+=timings[i];allocated+=GC.GetAllocatedBytesForCurrentThread()-before;}
 var wall=Stopwatch.GetElapsedTime(epoch);
 proc.Refresh();
 var cpuPercent=(proc.TotalProcessorTime-cpu).TotalSeconds*100/(wall.TotalSeconds*Environment.ProcessorCount);
 Array.Sort(timings);
 var result=new{cpuPercent,rssMiB=proc.WorkingSet64/1048576d,p50=timings[count/2],p95=timings[count*95/100],p99=timings[count*99/100],generatedPerSecond=count/wall.TotalSeconds,implementation=mode,width,height,centered,frames=count,msPerFrame=elapsed/count,allocatedBytesPerFrame=allocated/count,actualFrames=view is WallpaperView n?n.Frames:((LegacyWallpaperView)view).Frames};results.Add(result);Console.WriteLine(JsonSerializer.Serialize(result));
 if(!paired && (mode=="optimized"||mode=="stars"||mode=="mesh")&&width==1920&&!centered&&args.Length>0){Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(args[0]))!);bitmap.Save(Path.ChangeExtension(args[0],mode=="optimized"?"png":mode+".png"),new PngBitmapEncoderOptions());}
 (view as IDisposable)?.Dispose();
}
if(paired){
 var start=Stopwatch.GetTimestamp();
 var scene=new SceneDocument{Items=[new SceneItem{Kind="text",Text="Hibiki",X=.1,Y=.1,Width=.2,Height=.2}]};
 var canvas=new EditorCanvas(()=>scene){Snapping=false};
 var host=new Window{Width=1000,Height=600,Content=canvas};
 using var target=new RenderTargetBitmap(new PixelSize(1000,600));
 host.Show();
 Avalonia.Threading.Dispatcher.UIThread.RunJobs();
 target.Render(host);
 double canvasOpenMs=Stopwatch.GetElapsedTime(start).TotalMilliseconds;
 var origin=scene.Items[0].Bounds(canvas.Bounds.Size).Center;
 host.MouseDown(origin,Avalonia.Input.MouseButton.Left);
 double[] drag=new double[100];
 for(int i=0;i<drag.Length;i++){
  long begin=Stopwatch.GetTimestamp();
  host.MouseMove(origin+new Vector(i+1,0));
  Avalonia.Threading.Dispatcher.UIThread.RunJobs();
  target.Render(host);
  drag[i]=Stopwatch.GetElapsedTime(begin).TotalMilliseconds;
 }
 host.MouseUp(origin+new Vector(100,0),Avalonia.Input.MouseButton.Left);
 if(scene.Items[0].X<=.1)throw new Exception("Drag did not move the item");
 host.Close();
 Array.Sort(drag);
 Console.WriteLine(JsonSerializer.Serialize(new{implementation="headless-canvas",canvasOpenMs,dragP50=drag[50],dragP95=drag[95],dragP99=drag[99]}));
 return;
}
var random=new Random(42);
foreach(int rate in new[]{44100,48000,96000,192000}){
 // Compare the packed transform with independent mono transforms using the beta 6 response.
 var signal=Enumerable.Range(0,rate).Select(_=>(float)(random.NextDouble()-.5)).ToArray();
 var left=new float[signal.Length/2];var right=new float[left.Length];var antiphase=new float[signal.Length];
 for(int i=0;i<left.Length;i++){left[i]=signal[i*2];right[i]=signal[i*2+1];antiphase[i*2]=left[i];antiphase[i*2+1]=-left[i];}
 var legacy=new LegacySpectrum();legacy.Push(signal,signal.Length,2,rate);
 var optimized=new Spectrum();optimized.Push(signal,signal.Length,2,rate);
 var leftReference=new Spectrum();leftReference.Push(left,left.Length,1,rate);
 var rightReference=new Spectrum();rightReference.Push(right,right.Length,1,rate);
 var phaseTest=new Spectrum();phaseTest.Push(antiphase,antiphase.Length,2,rate);
 double Difference(double[] a,double[] b)=>a.Zip(b,(x,y)=>Math.Abs(x-y)).Max();
 var packed=optimized.Snapshot();var leftFrame=leftReference.Snapshot();
 if(Difference(packed.Bands,legacy.Snapshot().Bands)>1e-9)throw new Exception("Mixed spectrum differs from the stable FFT reference");
 double error=Math.Max(Difference(packed.LeftBands!,leftFrame.Bands),
  Math.Max(Difference(packed.RightBands!,rightReference.Snapshot().Bands),Difference(phaseTest.Snapshot().Bands,leftFrame.Bands)));
 if(error>1e-9)throw new Exception("Packed stereo FFT differs from independent channels: "+error);
 Console.WriteLine($"PASS independent stereo FFT equivalence and antiphase at {rate} Hz: error {error:E3}");
 foreach(string mode in new[]{"legacy-fft","optimized-fft"}){var watch=Stopwatch.StartNew();for(int i=0;i<8;i++){if(mode=="legacy-fft")legacy.Push(signal,signal.Length,2,rate);else optimized.Push(signal,signal.Length,2,rate);}watch.Stop();var r=new{implementation=mode,rate,msPerAudioSecond=watch.Elapsed.TotalMilliseconds/4};results.Add(r);Console.WriteLine(JsonSerializer.Serialize(r));}
}
if(args.Length>0){Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(args[0]))!);File.WriteAllText(args[0],JsonSerializer.Serialize(results,new JsonSerializerOptions{WriteIndented=true}));}
