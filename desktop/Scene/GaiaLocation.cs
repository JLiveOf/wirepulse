using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using System.Diagnostics;
namespace WirePulse;

// Session-only. The editor protocol exposes status, never coordinates.
internal static class GaiaLocation {
 static (float lat,float lon) position=(999,999);
 static readonly DispatcherTimer monitor=new(){Interval=TimeSpan.FromSeconds(3)};
 static bool capture,waiting;
 static int generation;
 static Window? dialog;
 internal static string Status=>waiting?"pending":position.lat<=90?"on":"off";
 internal static (float lat,float lon) Position=>waiting?(999f,999f):position;
 static GaiaLocation(){
  monitor.Tick+=(_,_)=>{
   bool open=Capturing();
   if(open&&!capture&&!waiting)Prompt(true,true);
   capture=open;
  };
 }
 static bool Capturing(){
  foreach(var name in new[]{"obs64","obs32","obs","Streamlabs Desktop","Streamlabs OBS","XSplit.Core","XSplit.Broadcaster","bdcam"}){
   var matches=Process.GetProcessesByName(name);
   foreach(var p in matches)p.Dispose();
   if(matches.Length>0)return true;
  }
  return false;
 }
 static void Off(){
  generation++;monitor.Stop();position=(999,999);waiting=false;
 }
 internal static void Toggle(){
  if(waiting||position.lat<=90){Off();dialog?.Close();return;}
  Prompt(Capturing(),false);
 }
 static void Prompt(bool stream,bool active){
  waiting=true;
  var w=dialog=new Window{Title=stream?"Tu ubicación podría quedar expuesta":"Ubicación de Gaia",Width=474,SizeToContent=SizeToContent.Height,Topmost=true,WindowStartupLocation=WindowStartupLocation.CenterScreen,CanResize=false};
  var body=new StackPanel{Margin=new Thickness(22),Spacing=10};
  w.Content=body;
  void Text(string text)=>body.Children.Add(new TextBlock{Text=text,TextWrapping=TextWrapping.Wrap});
  if(stream)Text("WirePulse ha detectado una aplicación de retransmisión o captura de pantalla. Al activar las funciones de ubicación de Gaia, algunos elementos de tu escritorio podrían revelar información sobre dónde te encuentras. Si estás retransmitiendo, especialmente ante una audiencia numerosa, te recomendamos mantener la ubicación desactivada o utilizar una ubicación aproximada.");
  Text("Gaia elige una vista terrestre de tu región. Puedes elegir una ciudad sin dar permiso o usar la ubicación del sistema. Solo se conserva en memoria durante esta sesión y WirePulse no envía coordenadas.");
  var city=new ComboBox{ItemsSource=new[]{"Madrid","Barcelona","Ciudad de México","Buenos Aires","Bogotá","Tokio","Sídney","Londres","Nueva York"},SelectedIndex=0};
  body.Children.Add(city);
  bool accepted=false;
  void ActionButton(string title,Action action,bool safe=false){
   var b=new Button{Content=title,IsDefault=safe,IsCancel=safe};
   b.Click+=(_,_)=>{accepted=true;w.Close();action();};
   body.Children.Add(b);
  }
  ActionButton(active?"Desactivar ubicación":"Mantener desactivada",Off,true);
  ActionButton("Usar ciudad seleccionada",()=>{
   (float,float)[] cities=[(40,-4),(41,2),(19,-99),(-35,-58),(5,-74),(36,140),(-34,151),(51,0),(41,-74)];
   Set(cities[Math.Max(0,city.SelectedIndex)],stream);
  });
  ActionButton("Usar ubicación aproximada",()=>{_=Locate(true,stream);});
  ActionButton(active?"Mantener activada":stream?"Activar igualmente":"Usar ubicación del sistema",()=>{
   if(active)Set(position,stream);else _=Locate(false,stream);
  });
  w.Closed+=(_,_)=>{dialog=null;if(!accepted)Off();};
  w.Show();w.Activate();
 }
 static void Set((float lat,float lon) point,bool warned){
  position=point;waiting=false;capture=warned;monitor.Start();
  if(!warned&&Capturing()){capture=true;Prompt(true,true);}
 }
 static async Task Locate(bool coarse,bool warned){
  int token=++generation;
#if WINDOWS
  try{
   var access=await Windows.Devices.Geolocation.Geolocator.RequestAccessAsync();
   if(token!=generation)return;
   if(access==Windows.Devices.Geolocation.GeolocationAccessStatus.Allowed){
    var locator=new Windows.Devices.Geolocation.Geolocator{DesiredAccuracyInMeters=coarse?50000u:1000u};
    var point=(await locator.GetGeopositionAsync(TimeSpan.FromMinutes(10),TimeSpan.FromSeconds(20))).Coordinate.Point.Position;
    if(token!=generation)return;
    float Round(double v)=>(float)(coarse?Math.Round(v/5)*5:v);
    Set((Round(point.Latitude),Round(point.Longitude)),warned);return;
   }
  }catch(Exception){ }
#else
  await Task.CompletedTask;
#endif
  if(token!=generation)return;
  Off();
  new Window{Title="Gaia",Width=390,Height=130,Topmost=true,Content=new TextBlock{Margin=new Thickness(16),TextWrapping=TextWrapping.Wrap,Text="Ubicación no disponible. Gaia sigue sin ubicación. Puedes seleccionar una ciudad manualmente."}}.Show();
 }
}
