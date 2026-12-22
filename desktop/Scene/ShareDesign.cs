using System.Diagnostics;
using System.Text.Json.Nodes;
using SkiaSharp;

namespace WirePulse;

internal static class ShareDesign {
 internal static void Prepare(LayoutPackage p,JsonObject request,bool community){
    p.Title=request["title"]?.GetValue<string>()??p.Title;
    p.Description=request["description"]?.GetValue<string>()??p.Description;
    p.Tags=request["tags"]?.GetValue<string>()??p.Tags;
    if(request["items"] is JsonArray selected){
      var ids=selected.Select(x=>x!.GetValue<string>()).ToHashSet();
      p.Scene.Items.RemoveAll(i=>!ids.Contains(i.Id));
      if(!p.Scene.Items.Any(i=>i.IsBackground))p.Background=new();
    }
    if(!community)return;
    p.Scene.Items.RemoveAll(i=>i.Kind is "text" or "widget" || i.BackgroundMode=="desktop"&&i.IsBackground);
    foreach(var i in p.Scene.Items){i.Name=i.Kind;i.Text="";i.Id=Guid.NewGuid().ToString("N");}
 }
 internal static async Task<JsonNode> Capture(WallpaperView view,Avalonia.PixelSize size,bool motion,JsonArray? selected,bool gif){
    var folder=Directory.CreateTempSubdirectory("WirePulsePreview-");
    var clock=new Stopwatch();
    int frames=0;
    try{
     view.CaptureSelection(selected?.Select(x=>x!.GetValue<string>()).ToHashSet());
     do{
      var source=new TaskCompletionSource<SKBitmap>(TaskCreationOptions.RunContinuationsAsynchronously);
      var info=new SKImageInfo(size.Width,size.Height,SKColorType.Bgra8888,SKAlphaType.Premul);
      int taken=0;
      view.SetPreviewCapture(surface=>{
        if(Interlocked.Exchange(ref taken,1)!=0||source.Task.IsCompleted)return;
        try{
         var pixels=new SKBitmap(info);
         if(!surface.ReadPixels(info,pixels.GetPixels(),pixels.RowBytes,0,0)){
           pixels.Dispose();throw new IOException("El fondo no está disponible.");
         }
         if(!source.TrySetResult(pixels))pixels.Dispose();
        }catch(Exception e){source.TrySetException(e);}
      });
      using var timeout=new CancellationTokenSource(2500);
      using var cancel=timeout.Token.Register(()=>source.TrySetCanceled());
      using var image=await source.Task;
      view.SetPreviewCapture(null);
      if(!clock.IsRunning)clock.Start();
      var time=clock.ElapsedMilliseconds;
      if(time>=3000)break;
      string path=Path.Combine(folder.FullName,time.ToString("D5")+(motion?".jpg":".png"));
      await Task.Run(()=>{
        using var encoded=image.Encode(motion?SKEncodedImageFormat.Jpeg:SKEncodedImageFormat.Png,97);
        using var file=File.Create(path);encoded.SaveTo(file);
      });
      frames++;
      if(motion)await Task.Delay((int)Math.Max(1,42+time-clock.ElapsedMilliseconds));
     }while(motion&&clock.ElapsedMilliseconds<3000);
     if(motion&&frames<2)throw new IOException("No hay suficientes fotogramas.");
     view.CaptureSelection(null);
     if(gif)await Task.Run(()=>GifPreview.Create(folder.FullName,size.Width,size.Height));
     return new JsonObject{["folder"]=folder.FullName,["width"]=size.Width,["height"]=size.Height};
    }catch{folder.Delete(true);throw;}
    finally{view.SetPreviewCapture(null);view.CaptureSelection(null);}
 }
}
