#if WINDOWS
using Microsoft.Web.WebView2.Core;
namespace WirePulse;

internal sealed partial class WindowsWidgetBrowser {
 public bool IsScene {get;}
 CoreWebView2SharedBuffer? shared;
 Action<IntPtr,int,int>? present;
 int generation,frameWidth,frameHeight;
 async Task PrepareScene(CoreWebView2 web){
  // One outstanding frame. Only the two trusted 3D pages receive a buffer.
  await web.AddScriptToExecuteOnDocumentCreatedAsync("""
    (()=>{
      const host=chrome.webview;
      let pixels,info,waiting=false;
      host.addEventListener("sharedbufferreceived",e=>{
        if(pixels)host.releaseBuffer(pixels.buffer);
        info=e.additionalData;
        pixels=new Uint8Array(e.getBuffer());
        waiting=false;
      });
      host.addEventListener("message",e=>{
        if(e.data===info?.id)waiting=false;
        if(typeof e.data==="boolean")window.wirePaused=e.data;
      });
      window.wirePresent=gl=>{
        if(!pixels||waiting||gl.drawingBufferWidth!==info.width||gl.drawingBufferHeight!==info.height)return;
        gl.readPixels(0,0,info.width,info.height,gl.RGBA,gl.UNSIGNED_BYTE,pixels);
        waiting=true;
        host.postMessage(String(info.id));
      };
    })();
    """);
  web.WebMessageReceived+=(_,e)=>{
   if(disposed||shared==null||e.WebMessageAsJson!=$"\"{generation}\"")return;
   try{present?.Invoke(shared.Buffer,frameWidth,frameHeight);}
   finally{if(!disposed)web.PostWebMessageAsJson(generation.ToString());}
  };
 }
 public void PauseScene(bool paused){
  if(loaded&&!disposed)controller?.CoreWebView2.PostWebMessageAsJson(paused?"true":"false");
 }
 public async Task Configure(int width,int height,Action<IntPtr,int,int> callback){
  await ready;
  if(disposed||controller==null||!loaded)return;
  var web=controller.CoreWebView2;
  if(shared==null||width!=frameWidth||height!=frameHeight){
   controller.Bounds=new System.Drawing.Rectangle(0,0,width,height);
   var next=web.Environment.CreateSharedBuffer(checked((ulong)(width*height*4)));
   try{
    web.PostSharedBufferToScript(next,CoreWebView2SharedBufferAccess.ReadWrite,
      System.Text.Json.JsonSerializer.Serialize(new{width,height,id=generation+1}));
   }catch{next.Dispose();throw;}
   shared?.Dispose();
   shared=next;generation++;frameWidth=width;frameHeight=height;present=callback;
  }
  if(audio!=null){
   string json=audio;audio=null;
   await web.ExecuteScriptAsync("window.wirepulseAudio="+json);
  }
 }
}
#endif
