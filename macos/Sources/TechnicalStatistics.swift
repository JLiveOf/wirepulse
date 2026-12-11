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
 @State private var expanded=false
 @State private var faceOffset=0.0
 @State private var faceAngle=0.0
 @State private var faceScale=1.0
 private static let gpuName=MTLCreateSystemDefaultDevice()?.name

 private var health:(face:String,title:String,color:Color,reason:String,recommendation:String) {
  guard let displays=sample?.displays,!displays.isEmpty else{
   return ("😌","Recopilando datos",.secondary,"Esperando mediciones de dibujo.","Espera a que comience el renderizado.")
  }
  let active=displays.filter{!$0.paused && $0.suspensionReason.isEmpty}
  let paused=displays.allSatisfy{$0.paused || ["pantalla completa","ventana maximizada"].contains($0.suspensionReason)}
  if paused{return ("😴","En reposo",.blue,"La animación está pausada.","Reanuda la animación para volver a medir.")}
  guard let ratio=active.filter({$0.targetFps>0 && $0.renderedFps>0}).map({$0.renderedFps/Double($0.targetFps)}).min() else{
   return ("😌","Recopilando datos",.secondary,"Esperando mediciones de dibujo.","Espera a que comience el renderizado.")
  }
  if ratio>=0.95{return ("😁","Rendimiento excelente",.green,"El dibujo está cerca del objetivo efectivo.","No necesitas cambiar ningún ajuste.")}
  if ratio>=0.8{return ("😌","Rendimiento correcto",.green,"El dibujo se mantiene cerca del objetivo.","Observa la cadencia si notas tirones.")}
  if ratio>=0.55{return ("😟","Rendimiento mejorable",.orange,"El dibujo está por debajo del objetivo.","Compara los FPS de actualización y dibujo.")}
  if ratio>=0.25{return ("😣","Rendimiento bajo",.orange,"El dibujo se mantiene lejos del objetivo.","Revisa los objetos activos y el motor gráfico.")}
  return ("😞","Rendimiento crítico",.red,"Llegan pocos dibujos respecto al objetivo.","Revisa los objetos activos y el motor gráfico.")
 }
 var body:some View {
  Section {
   HStack(spacing:16) {
    Text(health.face).font(.system(size:44)).accessibilityHidden(true)
     .offset(y:faceOffset).rotationEffect(.degrees(faceAngle)).scaleEffect(x:1,y:faceScale)
     .task(id:health.title+"|"+String(reduceMotion)){
      faceOffset=0;faceAngle=0;faceScale=1
      guard !reduceMotion else{return}
      var blink=false
      while !Task.isCancelled {
       let face=health.face
       withAnimation(.easeInOut(duration:0.14)){
        if blink || face=="😌"{faceScale=0.83}
        else if face=="😁"{faceOffset = -8}
        else if face=="😴"{faceAngle=9}
        else if face=="😟" || face=="😣"{faceAngle = -9}
        else {faceOffset=5}
       }
       do{try await Task.sleep(nanoseconds:140_000_000)}catch{return}
       withAnimation(.easeInOut(duration:0.14)){
        faceAngle = !blink && (face=="😟" || face=="😣") ? 7 : 0
        faceOffset=0;faceScale=1
       }
       do{try await Task.sleep(nanoseconds:140_000_000)}catch{return}
       withAnimation(.easeOut(duration:0.14)){faceAngle=0}
       blink.toggle()
       do{try await Task.sleep(nanoseconds:6_200_000_000)}catch{return}
      }
     }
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
   DisclosureGroup(isExpanded:$expanded){
    Text(L10n.text("El estado compara el dibujo con el objetivo efectivo de cada pantalla y distingue las pausas de una caída sostenida."))
   }label:{
    Button{
     withAnimation(reduceMotion ? nil : .default){expanded.toggle()}
    }label:{
     Text(L10n.text("Estados de rendimiento"))
      .frame(maxWidth:.infinity,alignment:.leading).contentShape(Rectangle())
    }.buttonStyle(.plain)
   }
  }.task{
   let url=FileManager.default.urls(for:.applicationSupportDirectory,in:.userDomainMask)[0].appendingPathComponent("WirePulse/status.json")
   let decoder=JSONDecoder()
   while !Task.isCancelled {
    if let data=try? Data(contentsOf:url),let next=try? decoder.decode(Sample.self,from:data),
       Date().timeIntervalSince1970-next.timestamp<5 {sample=next}
    else{sample=nil}
    try? await Task.sleep(nanoseconds:1_000_000_000)
   }
  }
 }
}
