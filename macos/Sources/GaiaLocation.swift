import AppKit
import SwiftUI
import CoreLocation

struct GaiaLocationControl:View {
 @ObservedObject var location=GaiaLocation.shared
 var body:some View {
  Toggle("Ubicación · solo esta sesión",isOn:Binding(get:{location.enabled},set:{on in
   if on {location.prompt()} else {location.disable()}
  })).toggleStyle(.switch)
  Text("La posición X/Y solo se aplica en modo manual. El director automático centra el planeta.").font(.caption)
 }
}

final class GaiaLocation:NSObject,ObservableObject,CLLocationManagerDelegate {
 static let shared=GaiaLocation()
 @Published private(set) var enabled=false
 private var point:(Float,Float)=(999,999)
 private var pending=false,coarse=false,warned=false
 private var manager:CLLocationManager?
 private var timer:Timer?
 var position:(Float,Float){enabled && !pending ? point : (999,999)}
 private var capturing:Bool {
  NSWorkspace.shared.runningApplications.contains { app in
   let name=app.localizedName?.lowercased() ?? ""
   return ["obs","obs studio","streamlabs desktop","streamlabs obs","xsplit broadcaster","screencaptureui","screenflow","camtasia"].contains(name) || app.bundleIdentifier=="com.obsproject.obs-studio"
  }
 }
 func disable(){
  timer?.invalidate();timer=nil
  manager?.delegate=nil;manager?.stopUpdatingLocation();manager=nil
  enabled=false;pending=false;point=(999,999)
 }
 private func use(_ value:(Float,Float)){
  point=value;pending=false;enabled=true
  timer?.invalidate()
  timer=Timer.scheduledTimer(withTimeInterval:3,repeats:true){[weak self] _ in
   guard let self,!self.pending else{return}
   if !self.capturing {self.warned=false}
   else if !self.warned {self.prompt()}
  }
 }
 func prompt(){
  guard !pending else{return}
  pending=true;warned=capturing
  let alert=NSAlert()
  alert.messageText=warned ? "Tu ubicación podría quedar expuesta" : "Ubicación de Gaia"
  let warning="WirePulse ha detectado una aplicación de retransmisión o captura de pantalla. Al activar las funciones de ubicación de Gaia, algunos elementos de tu escritorio podrían revelar información sobre dónde te encuentras. Si estás retransmitiendo, especialmente ante una audiencia numerosa, te recomendamos mantener la ubicación desactivada o utilizar una ubicación aproximada. "
  alert.informativeText=(warned ? warning : "")+"Gaia elige una vista terrestre de tu región. Puedes elegir una ciudad sin dar permiso o usar la ubicación del sistema. Solo se conserva en memoria durante esta sesión y WirePulse no envía coordenadas."
  let city=NSPopUpButton(frame:NSRect(x:0,y:0,width:235,height:28))
  city.addItems(withTitles:["Madrid","Barcelona","Ciudad de México","Buenos Aires","Bogotá","Tokio","Sídney","Londres","Nueva York"])
  alert.accessoryView=city
  alert.addButton(withTitle:enabled ? "Desactivar ubicación" : "Mantener desactivada")
  alert.addButton(withTitle:"Usar ubicación aproximada")
  alert.addButton(withTitle:enabled ? "Mantener activada" : warned ? "Activar igualmente" : "Usar ubicación del sistema")
  alert.addButton(withTitle:"Usar ciudad seleccionada")
  let choice=alert.runModal().rawValue
  switch choice {
  case 1003:
   let cities:[(Float,Float)]=[(40,-4),(41,2),(19,-99),(-35,-58),(5,-74),(36,140),(-34,151),(51,0),(41,-74)]
   use(cities[max(0,city.indexOfSelectedItem)])
  case 1002 where enabled:use(point)
  case 1001,1002:
   coarse=choice==1001
   locate()
  default:disable()
  }
 }
 private func locate(){
  let m=CLLocationManager()
  manager=m;m.delegate=self
  m.desiredAccuracy=coarse ? kCLLocationAccuracyThreeKilometers : kCLLocationAccuracyKilometer
  if m.authorizationStatus == .notDetermined {m.requestWhenInUseAuthorization()}
  else {locationManagerDidChangeAuthorization(m)}
 }
 func locationManagerDidChangeAuthorization(_ m:CLLocationManager){
  guard m === manager else{return}
  switch m.authorizationStatus {
  case .authorizedAlways,.authorizedWhenInUse:if pending{m.requestLocation()}
  case .denied,.restricted:failed()
  default:break
  }
 }
 func locationManager(_ m:CLLocationManager,didUpdateLocations locations:[CLLocation]){
  guard m === manager,pending,let p=locations.last,p.horizontalAccuracy>=0 else{return}
  func rounded(_ x:Double)->Float{Float(coarse ? (x/5).rounded()*5 : x)}
  use((rounded(p.coordinate.latitude),rounded(p.coordinate.longitude)))
 }
 func locationManager(_ m:CLLocationManager,didFailWithError error:Error){
  if m === manager {failed()}
 }
 private func failed(){
  disable()
  let alert=NSAlert()
  alert.messageText="Ubicación no disponible"
  alert.informativeText="Gaia sigue sin ubicación. Puedes seleccionar una ciudad manualmente."
  alert.runModal()
 }
}
