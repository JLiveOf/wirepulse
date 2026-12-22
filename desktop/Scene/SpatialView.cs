using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using System.Runtime.InteropServices;
using SkiaSharp;
#if WINDOWS
using Microsoft.Web.WebView2.Core;
#endif
namespace WirePulse;

internal sealed class SpatialView(SceneItem item,bool avatar,MediaService media,bool sharing=false):Control,IDisposable {
 [DllImport("Spatial")] static extern IntPtr wp_new(byte[]? data,int size);
 [DllImport("Spatial")] static extern void wp_observer(IntPtr scene,float latitude,float longitude);
 [DllImport("Spatial")] static extern void wp_free(IntPtr scene);
 [DllImport("Spatial")] static extern int wp_planet(IntPtr scene,byte[] mesh,int size,IntPtr rgba,int width,int height);
 [DllImport("Spatial")] static extern void wp_draw(IntPtr scene,[Out] byte[] pixels,int w,int h,float dt,float[] options);
 public SceneItem Item=item;
 IntPtr scene;
 internal bool WaitingForFrame=>image==null&&!failed&&!disposed&&IsEffectivelyVisible;
 WriteableBitmap? image;
 byte[] pixels=[];
 bool busy,disposed,failed;
 double elapsed;
 float Value(string key,float fallback=0){
  var s=Item.Style.GetValueOrDefault(key)?.ToString();
  if(bool.TryParse(s,out bool flag))return flag?1:0;
  if(s?.StartsWith('#')==true&&int.TryParse(s.AsSpan(1),System.Globalization.NumberStyles.HexNumber,null,out var rgb))return rgb&0xffffff;
  return float.TryParse(s,System.Globalization.CultureInfo.InvariantCulture,out float n)&&float.IsFinite(n)?n:fallback;
 }
 float[] Options(SpectrumFrame audio){
  float[] o=new float[36];
  o[0]=audio.Age<.5?(float)audio.Bands.DefaultIfEmpty().Max()*(avatar?Value("aGain",1):1):0;
  o[1]=(float)audio.Bpm;o[2]=(float)audio.OnsetPulse(.5);
  if(avatar){
   o[13]=media.ReactToMusic?media.DanceCue(o[0]>.014f):0;
   o[4]=Value("aState");o[5]=Value("aAmount",1);o[6]=Value("aMusic",1);o[7]=Value("aYaw");
   if(o[4]==0&&!media.ReactToMusic){o[0]=0;if(media.Watching)o[4]=13;}
   o[8]=Value("aFov",28);o[9]=Value("aLight",1);o[10]=Value("aFace",1);o[11]=Value("aBlink",1);o[12]=Value("aShader",8);
  }else{
   o[0]=media.ReactToMusic?(float)audio.MotionPulse(Value("gBpm")>0):0;
   o[3]=Value("gSpace",0x02040b);o[4]=Value("gSpin",.024f)*(Value("gReverse")>0?-1:1);
   o[5]=Value("gSpeed",1);o[6]=Value("gDuration",26);o[7]=Value("gShot");o[8]=Value("gAuto",1);
   o[9]=Value("gBlend",10);o[10]=Value("gX");o[11]=Value("gY");o[12]=Value("gSize",1);o[13]=Value("gMusic");
   o[14]=Value("gStars",1)*Value("gCount",40000);o[15]=Value("gGlow",.8f);
   o[16]=(Value("gHour",12)-12)*MathF.PI/12+.48f;o[17]=Value("gTilt",12)*MathF.PI/180;
   for(int i=0;i<10;i++)o[18+i]=Value("gView"+i,1);
   o[28]=Value("gMin",1.25f);o[29]=Value("gMax",9);o[30]=Value("gMotion",1);o[31]=Value("gDepth",.3f);
   o[32]=Value("gTwinkle");o[33]=Value("gTint",0xdfeaff);o[34]=Value("gLight",1);o[35]=Value("gAir",1);
  }
  return o;
 }
 void Load(byte[]? model){
  if(avatar&&model==null)throw new InvalidDataException("Avatar import failed");
  scene=wp_new(model,model?.Length??0);
  if(scene==IntPtr.Zero)throw new InvalidDataException("Invalid mesh");
  if(avatar)return;
  foreach(var name in new[]{"earth","moon"}){
   var path=Path.Combine(AppContext.BaseDirectory,"Spatial",name);
   var mesh=File.ReadAllBytes(path+".mesh");
   using var codec=SKCodec.Create(path+".png");
   using var bitmap=SKBitmap.Decode(codec,new SKImageInfo(codec.Info.Width,codec.Info.Height,SKColorType.Rgba8888,SKAlphaType.Unpremul));
   if(wp_planet(scene,mesh,mesh.Length,bitmap.GetPixels(),bitmap.Width,bitmap.Height)==0)throw new InvalidDataException(name);
  }
 }
 public async void Advance(double dt,SpectrumFrame audio){
  if(disposed||failed||Bounds.Width<1||Bounds.Height<1)return;
  elapsed+=dt;
  if(busy||image!=null&&elapsed<.015)return;
  busy=true;
  try{
   var delta=(float)elapsed*(avatar?Value("aOn",1)*Value("aSpeed",1):1);elapsed=0;
   var k=Math.Min(avatar?(TopLevel.GetTopLevel(this)?.RenderScaling??1):1,(avatar?1440:1280)/Math.Max(Bounds.Width,Bounds.Height));
   int w=Math.Max(1,(int)(Bounds.Width*k)),h=Math.Max(1,(int)(Bounds.Height*k));
   var o=Options(audio);
   var location=sharing?(lat:999f,lon:999f):GaiaLocation.Position;
   var model=scene==IntPtr.Zero&&avatar?await AvatarImport.Read():null;
   if(disposed)return;
   await Task.Run(()=>{
    if(scene==IntPtr.Zero)Load(model);
    if(pixels.Length!=w*h*4)pixels=new byte[w*h*4];
    if(!avatar)wp_observer(scene,location.lat,location.lon);
    wp_draw(scene,pixels,w,h,delta,o);
   });
   if(disposed)return;
   if(image==null||image.PixelSize!=new PixelSize(w,h)){
    image?.Dispose();image=new(new(w,h),new(96,96),PixelFormat.Bgra8888,AlphaFormat.Premul);
   }
   using(var fb=image.Lock())Marshal.Copy(pixels,0,fb.Address,pixels.Length);
   InvalidateVisual();
  }catch(Exception e){failed=true;System.Diagnostics.Trace.WriteLine("Spatial: "+e.GetType().Name);}
  finally{busy=false;if(disposed||failed)Release();}
 }
 public override void Render(DrawingContext c){if(image!=null)c.DrawImage(image,new Rect(Bounds.Size));}
 void Release(){if(scene!=IntPtr.Zero){wp_free(scene);scene=IntPtr.Zero;}}
 public void Dispose(){disposed=true;image?.Dispose();image=null;if(!busy)Release();}
}

internal static class AvatarImport {
#if WINDOWS
 static Task<byte[]?>? pending;
 static int revision=-1;
 public static Task<byte[]?> Read(){
  if(!LocalAvatar.Ready)return Task.FromResult<byte[]?>(null);
  if(revision!=LocalAvatar.Revision||pending==null||pending.IsFaulted||pending.IsCompletedSuccessfully&&pending.Result==null){
   revision=LocalAvatar.Revision;pending=ConvertModel();
  }
  return pending;
 }
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr CreateWindowEx(uint ex,string cls,string title,uint style,int x,int y,int w,int h,IntPtr parent,IntPtr menu,IntPtr instance,IntPtr parameter);
 [DllImport("user32.dll")]static extern bool DestroyWindow(IntPtr window);
 static async Task<byte[]?> ConvertModel(){
  var script=await Task.Run(LocalAvatar.Script);
  if(script==null)return null;
  var env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(Settings.Folder,"AvatarImport"));
  var host=CreateWindowEx(0,"STATIC","Avatar import",0,0,0,64,64,0,0,0,0);
  CoreWebView2Controller? controller=null;
  try{
   controller=await env.CreateCoreWebView2ControllerAsync(host);controller.IsVisible=false;
   var web=controller.CoreWebView2;
   var result=new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
   var url="https://import.invalid/"+Path.GetFileName(LocalAvatar.Page);
   web.SetVirtualHostNameToFolderMapping("import.invalid",Path.GetDirectoryName(LocalAvatar.Page)!,CoreWebView2HostResourceAccessKind.DenyCors);
   web.Settings.AreHostObjectsAllowed=false;web.Settings.AreDevToolsEnabled=false;
   web.NavigationStarting+=(_,e)=>e.Cancel=e.Uri!=url;
   web.NewWindowRequested+=(_,e)=>e.Handled=true;
   web.DownloadStarting+=(_,e)=>e.Cancel=true;
   web.PermissionRequested+=(_,e)=>e.State=CoreWebView2PermissionState.Deny;
   web.WebMessageReceived+=(_,e)=>{if(e.Source==url)result.TrySetResult(e.TryGetWebMessageAsString());};
   web.NavigationCompleted+=async (_,e)=>{
    if(!e.IsSuccess||web.Source!=url){result.TrySetResult("");return;}
    try{await web.ExecuteScriptAsync(script+".then(s=>window.chrome.webview.postMessage(s)).catch(()=>window.chrome.webview.postMessage(''))");}
    catch(Exception){result.TrySetResult("");}
   };
   web.Navigate(url);
   var data=await result.Task.WaitAsync(TimeSpan.FromSeconds(60));
   return data.Length is >0 and <67108864?Convert.FromBase64String(data):null;
  }finally{controller?.Close();DestroyWindow(host);}
 }
#else
 public static Task<byte[]?> Read()=>Task.FromResult<byte[]?>(null);
#endif
}
