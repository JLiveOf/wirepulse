import SwiftUI
import Metal

struct MacTechnicalStatistics: View {
 struct Display: Decodable, Identifiable {
  let name:String,refreshHz:Int,renderedFps:Double,suspensionReason:String,targetFps:Int,paused:Bool
  let objects:[String:Int]?
  var id:String{name}
 }
 struct Sample: Decodable {
  let displays:[Display],audioStatus:String,nativeRenderer:String,timestamp:Double
 }
 @Environment(\.accessibilityReduceMotion) private var reduceMotion
 @State private var sample:Sample?
 @State private var bounce=false
 private static let gpuName=MTLCreateSystemDefaultDevice()?.name

 private var health:(face:String,title:String,color:Color,reason:String,recommendation:String) {
  guard let displays=sample?.displays,!displays.isEmpty else{
   return ("😌","Recopilando datos",.secondary,"Esperando mediciones de dibujo.","Espera a que comience el renderizado.")
  }
  let active=displays.filter{!$0.paused && $0.suspensionReason.isEmpty}
  if active.isEmpty{return ("😴","En reposo",.blue,"La animación está pausada.","Reanuda la animación para volver a medir.")}
  guard let ratio=active.filter({$0.targetFps>0 && $0.renderedFps>0}).map({$0.renderedFps/Double($0.targetFps)}).min() else{
   return ("😌","Recopilando datos",.secondary,"Esperando mediciones de dibujo.","Espera a que comience el renderizado.")
  }
  if ratio>=0.95{return ("😁","Rendimiento excelente",.green,"El dibujo está cerca del objetivo efectivo.","No necesitas cambiar ningún ajuste.")}
  if ratio>=0.8{return ("😌","Rendimiento correcto",.green,"El dibujo se mantiene cerca del objetivo.","Observa la cadencia si notas tirones.")}
  if ratio>=0.55{return ("😟","Rendimiento mejorable",.orange,"El dibujo está por debajo del objetivo.","Compara los FPS de actualización y dibujo.")}
  if ratio>=0.25{return ("😴","Rendimiento bajo",.orange,"El dibujo se mantiene lejos del objetivo.","Revisa los objetos activos y el motor gráfico.")}
  return ("😞","Rendimiento crítico",.red,"Llegan pocos dibujos respecto al objetivo.","Revisa los objetos activos y el motor gráfico.")
 }
 var body:some View {
  Section {
   HStack(spacing:16) {
    Text(health.face).font(.system(size:44)).accessibilityHidden(true)
     .offset(y:bounce ? (health.face=="😁" ? -5 : 3) : 0)
     .animation(reduceMotion ? nil : .easeInOut(duration:0.17),value:bounce)
    VStack(alignment:.leading,spacing:4){
     Text(L10n.text(health.title)).font(.title2).foregroundStyle(health.color)
     Text(L10n.text(health.reason)).foregroundStyle(.secondary)
    }
   }
   LabeledContent(L10n.text("Procesamiento de audio"),value:sample.map{L10n.text($0.audioStatus)} ?? "—")
   Text(L10n.text("Estabilidad: sin medición continua.")).foregroundStyle(.secondary)
  }
  Section(L10n.text("Pantallas")){
   ForEach(Array((sample?.displays ?? []).enumerated()),id:\.offset){entry in
    let display=entry.element
    VStack(alignment:.leading,spacing:3){
     Label(display.name,systemImage:"display")
     Text(String(format:L10n.text("Refresco %d Hz · Objetivo %d FPS · Dibujo %.0f FPS"),display.refreshHz,display.targetFps,display.renderedFps))
      .foregroundStyle(.secondary)
     if let counts=display.objects{
      Text(String(format:L10n.text("Objetos visibles: %d de %d · %d fotos · %d GIF · %d vídeos · %d widgets"),
                  counts["visible"] ?? 0, counts["total"] ?? 0, counts["stillImages"] ?? 0,
                  counts["gifs"] ?? 0, counts["videos"] ?? 0, counts["widgets"] ?? 0)).foregroundStyle(.secondary)
     }
     if !display.suspensionReason.isEmpty{Text(L10n.text(display.suspensionReason)).foregroundStyle(.secondary)}
    }
   }
  }
  Section(L10n.text("Sistema")){
   if let engine=sample?.nativeRenderer{Text([engine,Self.gpuName].compactMap{$0}.joined(separator:" · "))}
   Text(L10n.text("Sin datos de actualización, CPU de dibujo o caché.")).foregroundStyle(.secondary)
  }
  Section(L10n.text("Recomendación")){
   Text(L10n.text(health.recommendation))
   DisclosureGroup(L10n.text("Estados de rendimiento")){
    Text(L10n.text("El estado compara el dibujo con el objetivo efectivo de cada pantalla y distingue las pausas de una caída sostenida."))
   }
  }.task{
   let url=FileManager.default.urls(for:.applicationSupportDirectory,in:.userDomainMask)[0].appendingPathComponent("WirePulse/status.json")
   let decoder=JSONDecoder()
   while !Task.isCancelled {
    let previous=health.title
    if let data=try? Data(contentsOf:url),let next=try? decoder.decode(Sample.self,from:data),
       Date().timeIntervalSince1970-next.timestamp<5 {sample=next}
    else{sample=nil}
    if previous != health.title && !reduceMotion {
     bounce=true
     try? await Task.sleep(nanoseconds:180_000_000)
     bounce=false
    }
    try? await Task.sleep(nanoseconds:1_000_000_000)
   }
  }
 }
}
