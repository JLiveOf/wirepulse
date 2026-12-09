using Avalonia.Threading;
using System.Text.Json;
using System.Text.Json.Nodes;
namespace WirePulse;
public sealed partial class App {
 INativeUiHost CreateExperienceHost(){
#if WINDOWS
 return new WindowsSettingsHost(ExperienceRequest);
#else
 return new LinuxSettingsHost(ExperienceRequest);
#endif
 }
 INativeUiHost? experience;SetupMusic? experienceMusic;UpdateRelease? experienceRelease;bool experienceSetup,experienceNews,setupMusicMuted;string experienceStatus="";double experienceProgress;bool experienceInstalling,experienceFinished,experienceHandedOff;
 bool ShowNativeExperience(bool setup,bool news){if(!OperatingSystem.IsWindows()&&(!OperatingSystem.IsLinux()||!LinuxSettingsHost.Available))return false;if(experience!=null){return true;}setupMusicMuted=false;experienceSetup=setup;experienceNews=news;experienceRelease=null;experienceStatus="";experienceFinished=false;experienceHandedOff=false;experience=CreateExperienceHost();if(!experience.Show(true)){experience.Dispose();experience=null;return false;}welcomePending=true;return true;}
 bool ShowNativeUpdate(UpdateRelease release){if(!ShowNativeExperience(false,false))return false;experienceRelease=release;return true;}
 void MaintainNativeExperience(){if(experience!=null&&!experience.Alive){experience.Dispose();experience=null;welcomePending=false;experienceMusic?.Dispose();experienceMusic=null;experienceRelease=null;if(experienceFinished)_=UpdateService.Current.CheckAsync();}}
 JsonNode ExperienceRequest(JsonObject request){string op=request["op"]?.GetValue<string>()??"get";
  if(op=="expanded"){
   experienceMusic??=new();
   experienceMusic.Muted=request["news"]?.GetValue<bool>()==true?welcomeState.NewsMusicMuted:setupMusicMuted;
   experienceMusic.Start();
  }
  if(op=="mute-news"){
   bool muted=!welcomeState.NewsMusicMuted;
   welcomeState.NewsMusicMuted=muted;
   if(experienceMusic!=null)experienceMusic.Muted=muted;
  }
  if(op=="mute"){
   setupMusicMuted=!setupMusicMuted;
   if(experienceMusic!=null)experienceMusic.Muted=setupMusicMuted;
  }
  if(op=="save"){var registration=new StartupRegistration();bool enabled=request["startup"]?.GetValue<bool>()==true;if(enabled&&request["priority"]?.GetValue<bool>()==true)registration.SetPriority(true);else registration.SetEnabled(enabled);UpdateService.Current.Configure(channel:request["channel"]?.GetValue<string>(),automatic:request["automatic"]?.GetValue<bool>());settings.SuspendFullscreen=request["pauseFullscreen"]?.GetValue<bool>()??settings.SuspendFullscreen;settings.SuspendMaximized=request["pauseMaximized"]?.GetValue<bool>()??settings.SuspendMaximized;settings.StartupAsked=true;settings.Save();welcomeState.ShowOnStartup=request["splash"]?.GetValue<bool>()==true;welcomeState.Complete(UpdateService.InstalledVersion);experienceSetup=false;}
  if(op=="finish"){_=FinishNativeExperience();}
  if(op=="ack")welcomeState.CompleteNews(UpdateService.NewsIdentity);
  if(op=="skip"&&experienceRelease!=null)UpdateService.Current.Configure(skipped:experienceRelease.Identity);
  if(op=="never")UpdateService.Current.Configure(automatic:false);
  if(op=="install"&&experienceRelease!=null&&!experienceInstalling){experienceInstalling=true;_=InstallNativeUpdate(experienceRelease);}
  var start=new StartupRegistration();return JsonSerializer.SerializeToNode(new{language=L10n.Language,setup=experienceSetup,news=experienceNews,version=UpdateService.InstalledVersion,notes=WhatsNewContent.Current.Features,startup=start.Enabled,priority=start.PriorityEnabled,automatic=UpdateService.Current.Preferences.Automatic,channel=UpdateService.Current.Preferences.Channel,splash=welcomeState.ShowOnStartup,pauseFullscreen=settings.SuspendFullscreen,pauseMaximized=settings.SuspendMaximized,muted=setupMusicMuted,newsMuted=welcomeState.NewsMusicMuted,update=experienceRelease?.DisplayTag,status=experienceStatus,progress=experienceProgress,installing=experienceInstalling,handedOff=experienceHandedOff,finished=experienceFinished},new JsonSerializerOptions{PropertyNamingPolicy=JsonNamingPolicy.CamelCase})!;
 }
 async Task FinishNativeExperience(){experienceMusic?.Dispose();using var effect=new WelcomeSound();effect.Play("Shutdown.wav");await Task.Delay(600);experienceFinished=true;}
 async Task InstallNativeUpdate(UpdateRelease release){try{experienceStatus=L10n.Text("Descargando actualización…");var package=await UpdateService.Current.DownloadAsync(release,new Progress<double>(p=>experienceProgress=p),CancellationToken.None);experienceStatus=L10n.Text("Instalando actualización…");if(await UpdateInstaller.StartAsync(package,release.Tag)){experienceInstalling=false;await Task.Delay(500);experience?.Terminate();(ApplicationLifetime as Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime)?.Shutdown();}else{experienceHandedOff=true;experienceStatus=L10n.Text("Completa la instalación en el gestor de paquetes y reinicia WirePulse.");}}catch(Exception error){experienceStatus=L10n.Text("No se pudo actualizar: ")+error.Message;}finally{experienceInstalling=false;}}
}
