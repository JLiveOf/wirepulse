using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using System.Text.Json;
using System.Text.Json.Nodes;
namespace WirePulse;
public sealed partial class App {
 internal const string FullResetMessage = "Se borrarán los ajustes, los diseños de todas las pantallas y los archivos importados en WirePulse. La app se reiniciará con la configuración inicial.";

 internal static readonly string[] ResettableSettingsPages=["Audio","Conexiones de terceros","Rendimiento","Inicio"];
 internal const string PageResetMessage="Se restablecerán los ajustes de esta página.";
 internal const string AllSettingsResetMessage="Se restablecerán todos los ajustes. Los diseños y archivos se conservan.";

 internal void ResetSettingsOnly(string? category)
 {
  if(editor!=null)throw new InvalidOperationException(L10n.Text("Guarda o cancela el editor antes de restablecer WirePulse."));
  if(category!=null&&!ResettableSettingsPages.Contains(category))throw new ArgumentException("Página desconocida");
  foreach(var page in category==null?ResettableSettingsPages:[category]){
   if(page=="Inicio"){
    var registration=new StartupRegistration();
    if(OperatingSystem.IsWindows())registration.RemoveOwned();
    else if(registration.Enabled)registration.SetEnabled(false);
    UpdateService.Current.Configure(channel:"stable",automatic:true,skipped:"");
    welcomeState.ShowOnStartup=false;
    L10n.SetPreference("system");
   }
   if(page=="Rendimiento")
    foreach(var profile in available.Values.Distinct())profile.ResetPreferences(page);
   settings.ResetPreferences(page);
  }
 }

 bool resettingEverything;
 string bluetoothError="";

 internal async Task ResetEverything()
 {
  if(resettingEverything||editor!=null||welcome!=null||welcomePending)
   throw new InvalidOperationException(L10n.Text("Guarda o cancela el editor antes de restablecer WirePulse."));

  var folder=Path.GetFullPath(Settings.Folder);
  var expected=Path.GetFullPath(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"WirePulse"));
  if(!string.Equals(folder,expected,StringComparison.Ordinal))throw new IOException("Unexpected WirePulse settings path.");

  CloseObsOutput();
  obsEnabled=false;
  resettingEverything=true;
  try{
   CloseWalls();
   await statusWrite;
   await Task.Run(async ()=>{ settings.ClearExternalCiderToken(); foreach(var profile in profiles.Values)profile.ClearExternalCiderToken(); await RemoveResetFolder(folder); });
  }catch{
   resettingEverything=false;
   CreateWalls();
   throw;
  }

  settings.Ephemeral=true;
  foreach(var profile in profiles.Values)profile.Ephemeral=true;
  try{
   var registration=new StartupRegistration();
   if(OperatingSystem.IsWindows())registration.RemoveOwned();
   else if(registration.Enabled)registration.SetEnabled(false);
  }catch(Exception error){System.Diagnostics.Trace.WriteLine(error);}
  Program.RestartRequested=true;
  DispatcherTimer.RunOnce(()=>(ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.Shutdown(),TimeSpan.FromMilliseconds(250));
 }

 internal static async Task RemoveResetFolder(string folder)
 {
  // Native video disposal drains its last GPU frame asynchronously. Retry from a worker
  // so the UI dispatcher can finish shutdown and Media Foundation can release the file.
  for(int attempt=0;;attempt++){
   try{
    if(Directory.Exists(folder))Directory.Delete(folder,recursive:true);
    return;
   }catch(IOException error) when(OperatingSystem.IsWindows() && (error.HResult & 0xFFFF) is 32 or 33 && attempt<30){
    await Task.Delay(100).ConfigureAwait(false);
   }
  }
 }

 async Task<JsonNode> ResetEverythingRequest(){
  await ResetEverything();
  return new JsonObject{["restarting"]=true};
 }

 JsonNode WindowsSettingsRequest(JsonObject request){
  if(request["op"]?.GetValue<string>().StartsWith("editor-",StringComparison.Ordinal)==true)return editor?.WindowsRequest(request)??new JsonObject{["open"]=false};
  string op=request["op"]?.GetValue<string>()??"get",profile=request["profile"]?.GetValue<string>()??"";
  var target=settings.IndependentDisplays&&available.TryGetValue(profile,out var selected)?selected:settings;
  if(request["global"]?.GetValue<bool>()==true)target=settings;
  Avalonia.Size wallSize()=>walls.FirstOrDefault(w=>ReferenceEquals(w.View.Configuration,target))?.View.Bounds.Size??walls.FirstOrDefault()?.View.Bounds.Size??new Avalonia.Size(1920,1080);
  switch(op){
   case "gtk-test-welcome":if(Program.Option("--gtk-ui-test-output")==null)throw new InvalidOperationException("Solo para pruebas");Dispatcher.UIThread.Post(()=>ShowNativeExperience(true,true));break;
   case "obs-output":
    ChangeObsOutput(request);
    break;
   case "gtk-test-finish":{var output=Program.Option("--gtk-ui-test-output")??throw new InvalidOperationException("Solo para pruebas");if(!new[]{settings}.Concat(available.Values).Any(p=>p.Scene?.Items.Any(i=>i.Kind=="text")==true&&p.Scene.Items.Any(i=>i.Kind=="image")))throw new InvalidOperationException("El editor no guardó sus objetos");File.WriteAllText(output,request["value"]!.ToJsonString());DispatcherTimer.RunOnce(()=>(ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.Shutdown(),TimeSpan.FromMilliseconds(500));break;}
   case "bluetooth-enable":
   case "bluetooth-connect":
   case "bluetooth-disconnect":
    if(Program.SafeMode)throw new InvalidOperationException(L10n.Text("Modo seguro"));
    Dispatcher.UIThread.Post(async()=>{
     try{
      bluetoothError="";
      if(op=="bluetooth-enable")await bluetooth.SetEnabled(request["value"]?.GetValue<bool>()==true);
      else if(op=="bluetooth-connect")await bluetooth.Connect(request["value"]?.GetValue<string>()??"");
      else await bluetooth.Disconnect();
      if(!quitting)ApplyAudioSettings();
     }catch(Exception e){bluetoothError=e is InvalidOperationException ? e.Message : L10n.Text("No se pudo abrir la conexión Bluetooth.");}
    });
    break;
   case "language":L10n.SetPreference(request["value"]!.GetValue<string>());break;
   case "open-legal":{
    var directory=Path.Combine(AppContext.BaseDirectory,"Legal");
    if(Directory.Exists(directory))System.Diagnostics.Process.Start(OperatingSystem.IsLinux()
     ? new System.Diagnostics.ProcessStartInfo("xdg-open"){ArgumentList={directory},UseShellExecute=false}
     : new System.Diagnostics.ProcessStartInfo(directory){UseShellExecute=true});
    break;
   }
   case "support-ko-fi":SupportCredits.Current.Open();break;
   case "report-bug":OpenBugReport();break;
   case "show-news":if(Program.SafeMode)throw new InvalidOperationException(L10n.Text("Modo seguro"));Dispatcher.UIThread.Post(ShowReleaseNotes);break;
   case "update-channel":UpdateService.Current.Configure(channel:request["value"]!.GetValue<string>());break;
   case "show-splash":welcomeState.ShowOnStartup=request["value"]!.GetValue<bool>();break;
   case "update-automatic":UpdateService.Current.Configure(automatic:request["value"]!.GetValue<bool>());break;
   case "update-check":_=UpdateService.Current.CheckAsync(true);break;
   case "gradient":{string key=request["key"]!.GetValue<string>();if(!target.Specs.Any(s=>s.Key==key&&s.Kind=="color"))throw new ArgumentException("Propiedad desconocida");target.Gradients[key]=(request["value"]!.Deserialize<GradientSpec>(LayoutPackage.Json)??new()).Clean();target.Save();break;}
   case "set":{
    string key=request["key"]!.GetValue<string>();var spec=target.Specs.FirstOrDefault(s=>s.Key==key)??throw new ArgumentException("Control desconocido");var value=request["value"];
    if(spec.Kind=="slider"){double number=value!.GetValue<double>();if(!double.IsFinite(number))throw new ArgumentException("Valor inválido");target.Set(key,Math.Clamp(number,spec.Min,spec.Max));}
    else if(spec.Kind is "bool" or "toggle")target.Set(key,value!.GetValue<bool>());
    else{string text=value!.GetValue<string>();if(spec.Kind=="color"&&!Avalonia.Media.Color.TryParse(text,out _))throw new ArgumentException("Color inválido");target.Set(key,text);}break;
   }
   case "display-layout-mode":
    ChangeDisplayLayoutMode(request["value"]?.GetValue<string>() ?? "",profile);
    break;
   case "property":{
    string key=request["key"]!.GetValue<string>();
    string[] allowed=["RenderProfile","SuspendMaximized","SuspendFullscreen","BackgroundStyle","ClockFont","MediaSource","CiderUrl","CiderToken","LrclibAppId","FocusMusicAudio","EstimateBpm","UseCiderBpm","TempoPulses","SmartReactions","BassPulses","WindowsEngine","WindowsRenderer"];
    if(!allowed.Contains(key))throw new ArgumentException("Propiedad desconocida");var property=typeof(Settings).GetProperty(key)!;var value=request["value"]!.Deserialize(property.PropertyType);
    if(key=="CiderUrl"&&(!(value is string url)||!Uri.TryCreate(url,UriKind.Absolute,out var uri)||!uri.IsLoopback||uri.Scheme!="http"))throw new ArgumentException("Cider requiere una dirección HTTP local.");
    if(key=="CiderUrl"&&settings.CiderUrl!=(string?)value)settings.CiderToken="";
    if(key=="WindowsEngine")value=RenderEngines.Normalize((string?)value);if(key=="WindowsRenderer")value=GraphicsBackend.Normalize((string?)value);
    var owner=key is "UseCiderBpm" or "TempoPulses" or "EstimateBpm" or "BassPulses" or "SmartReactions"?settings:target;property.SetValue(owner,value);owner.Save();break;
   }
#if WINDOWS
   case "layout-capture":{
    if(editor!=null)throw new InvalidOperationException("Cierra el editor antes de capturar.");
    var wall=walls.FirstOrDefault(w=>w.Name==profile&&ReferenceEquals(w.View.Configuration,target))??walls.First(w=>ReferenceEquals(w.View.Configuration,target));
    WindowsSettingsHost.Preview=ShareDesign.Capture(wall.View,wall.Bounds.Size,request["motion"]?.GetValue<bool>()==true,request["items"] as JsonArray,request["gif"]?.GetValue<bool>()==true);
    return new JsonObject();
   }
#endif
   case "layout-title":target.DesignTitle=request["title"]?.GetValue<string>()??"";target.Save();break;
   case "layout-snapshot":if(editor!=null)throw new InvalidOperationException("Guarda o cancela el editor antes de exportar.");return JsonSerializer.SerializeToNode(LayoutPackage.Create(target,wallSize()),LayoutPackage.Json)!;
   case "layout-apply":if(editor!=null)throw new InvalidOperationException("Guarda o cancela el editor antes de importar.");request["layout"]!.Deserialize<LayoutPackage>(LayoutPackage.Json)!.Apply(target);break;
   case "edit":if(Program.SafeMode)throw new InvalidOperationException(L10n.Text("Modo seguro"));ShowEditor(target,null,false,display:profile);break;
   case "tutorial-guide":if(!ShowNativeExperience(false,false,target))ShowFallbackGuide(target);break;
   case "tutorial":ShowEditor(target,null,true,request["value"]?.GetValue<bool>()==true);break;
   case "reset-preferences":ResetSettingsOnly(request["category"]?.GetValue<string>());break;
   case "startup-priority":new StartupRegistration().SetPriority(request["value"]!.GetValue<bool>());settings.StartupAsked=true;settings.Save();break;
   case "startup":new StartupRegistration().SetEnabled(request["value"]!.GetValue<bool>());settings.StartupAsked=true;settings.Save();break;
   case "pause":settings.Paused=request["value"]!.GetValue<bool>();foreach(var p in profiles.Values)p.Paused=settings.Paused;break;
   case "audio":if(Program.SafeMode)throw new InvalidOperationException(L10n.Text("Modo seguro"));if(!audioPaused){audio.Dispose();audioPaused=true;}else{audio=CreateAudioCapture();audio.Start();audioPaused=false;}break;
   case "restart":Dispatcher.UIThread.Post(()=>{Program.RestartRequested=true;(ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.Shutdown();});break;
   case "test-finish":if(Program.Option("--winui-test-output")==null)throw new InvalidOperationException("Solo disponible en pruebas");Dispatcher.UIThread.Post(()=>(ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.Shutdown());break;
   case "avatar-clear":
   case "avatar-select":
   case "avatar-enable":
    if(request["op"]!.GetValue<string>()=="avatar-select")LocalAvatar.Select(request["value"]!.GetValue<string>());
    else if(request["op"]!.GetValue<string>()=="avatar-clear")LocalAvatar.Clear(request["value"]!.GetValue<string>());
    else LocalAvatar.Enable(request["value"]!.GetValue<bool>());
    foreach(var wall in walls)wall.View.UpdateScene();
    break;
   case "get":break;
   default:throw new ArgumentException("Acción desconocida");
  }
  object Values(Settings s)=>new{gradients=s.Gradients,values=s.Values,scene=s.Scene!=null,profile=s.RenderProfile,backgroundStyle=s.BackgroundStyle,clockFont=s.ClockFont,suspendMaximized=s.SuspendMaximized,suspendFullscreen=s.SuspendFullscreen};
  var spectrumFrame=spectrum.Snapshot();
  var song=media.Current;
  var musicKey=song.Provider=="Cider" && song.Title.Length>0 && (DateTimeOffset.UtcNow-song.Updated).TotalSeconds<6 ? song.MusicalKey : "";
  var ciderTempo=settings.UseCiderBpm?PlaybackTempo.FromCider(song):0;
  var metrics=spectrum.Analysis;
  bool audible=spectrumFrame.Age<.5 && metrics.Rms>0;
  string analysis=spectrumFrame.Age<.5 ? metrics.Describe() : "";
  if(settings.UseCiderBpm && ciderTempo==0)analysis=L10n.Text(song.Provider=="Cider" && song.Playing && (DateTimeOffset.UtcNow-song.Updated).TotalSeconds<6?"Cider no indica los BPM de esta canción":"Esperando reproducción en Cider")+"\n"+analysis;
  if(musicKey.Length>0)analysis=L10n.Text("Tonalidad de Cider")+"   "+musicKey+"\n"+analysis;
  bool startup=false,startupPriority=false;
  // The Windows pipe host supplies these values outside the render dispatcher.
  if(!OperatingSystem.IsWindows())try{var registration=new StartupRegistration();startup=registration.Enabled;startupPriority=registration.PriorityEnabled;}catch{}
  var receiver=bluetooth.State;
  return JsonSerializer.SerializeToNode(new{obs=ObsStatus(),bluetooth=new{enabled=receiver.Enabled,status=L10n.Text(receiver.Status),error=bluetoothError,devices=receiver.Devices.Select(d=>new{id=d.Id,name=d.Name}),connectedId=receiver.ConnectedId},supporters=SupportCredits.Current.Supporters,language=L10n.Language,languagePreference=L10n.Preference,showSplash=welcomeState.ShowOnStartup,updates=new{channel=UpdateService.Current.Preferences.Channel,automatic=UpdateService.Current.Preferences.Automatic,status=L10n.Text(UpdateService.Current.Status),installed=UpdateService.InstalledVersion},global=Values(settings),displays=available.ToDictionary(p=>p.Key,p=>Values(p.Value)),specs=settings.Specs.Where(s=>s.Key is not ("backgroundimage" or "dim")).Select(s=>new{key=s.Key,title=s.Title,kind=s.Kind,group=s.Group,min=s.Min,max=s.Max,step=s.Step}),independent=settings.IndependentDisplays,mediaSource=settings.MediaSource,avatarEnabled=LocalAvatar.Enabled,avatarBody=LocalAvatar.Status("body"),avatarData=LocalAvatar.Status("resource"),avatarMii=LocalAvatar.Status("character"),ciderUrl=settings.CiderUrl,ciderToken=settings.CiderToken,lrclibAppId=settings.LrclibAppId,focusMusicAudio=settings.FocusMusicAudio,estimateBpm=settings.EstimateBpm,useCiderBpm=settings.UseCiderBpm,tempoPulses=settings.TempoPulses,smartReactions=settings.SmartReactions,bassPulses=settings.BassPulses,engine=settings.WindowsEngine,renderer=settings.WindowsRenderer,activeEngine=RenderEngines.Requested,activeRenderer=GraphicsBackend.Requested,startup,startupPriority,paused=settings.Paused,audioRunning=!audioPaused,audio=L10n.Text(audioPaused?"Captura detenida":audio.Status),sampleRate=spectrumFrame.SampleRate,fft=spectrumFrame.FftSize,meterPath=SettingsMeterPath(),bands=spectrumFrame.Bands,age=spectrumFrame.Age,analysis,ciderTempo,bpm=ciderTempo>0?ciderTempo:audible && spectrumFrame.BeatConfidence>=.45?spectrumFrame.Bpm:0,confidence=spectrumFrame.BeatConfidence,media=L10n.Text(media.Status),cachedGifBytes=ImageFrames.CachedFrameBytes,retainedImageTextureBudgetBytes=ImageFrames.CachedTextureBytes,cpuPercent,userCpuPercent,managedMiB=GC.GetTotalMemory(false)/1048576d,workingSetMiB=Environment.WorkingSet/1048576d,fluencyRating,fluencyVariable=fluencyHistory.Variable,performance=walls.Select(w=>new{name=w.Name,fps=w.Covered?0:w.View.Statistics.Fps,target=w.Target,refreshHz=w.Hz,scheduledFps=w.Covered?0:w.Updates.Fps,updateCpuMs=w.Updates.DrawMs,nativeRequests=w.View.Statistics.Requests,nativeAttempts=w.View.Statistics.Attempts,nativeTextureMisses=w.View.Statistics.Unavailable,objects=w.View.ObjectStatistics,frameClock=w.IndependentClock?"Win32":"Avalonia",drawMs=w.View.Statistics.DrawMs,backend=w.View.EngineStatus,paused=w.View.Configuration.Paused,measuresDrawing=w.View.MeasuresContinuousDrawing,profile=w.View.Configuration.RenderProfile,suspended=w.SuspensionReason})})!;
 }
}
