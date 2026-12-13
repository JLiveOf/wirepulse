import SwiftUI
import Metal

struct MacTechnicalStatistics: View {
 struct Display: Decodable, Identifiable {
  let name:String,refreshHz:Int,renderedFps:Double,suspensionReason:String,targetFps:Int,paused:Bool
  let measuresDrawing:Bool?
  var measurable:Bool{measuresDrawing == true && !paused && suspensionReason.isEmpty && targetFps>0}
  let objects:[String:Int]?
  var id:String{name}
 }
 struct Sample: Decodable {
  let displays:[Display],audioStatus:String,nativeRenderer:String,timestamp:Double
 }
 @Environment(\.accessibilityReduceMotion) private var reduceMotion
 @State private var sample:Sample?
 @State private var expanded=false
 @State private var fluencySamples:[Double]=[]
 @State private var fluencyRating:Int?
 @State private var fluencyDisplays:[String]=[]
 @State private var fluencyVariable=false

 private func trackFluency(_ next:Sample?) {
  let active=next?.displays.filter { $0.measurable } ?? []
  let signature=active.map { $0.name + "|" + String($0.targetFps) }
  if signature != fluencyDisplays || active.isEmpty {
   fluencySamples=[]
   fluencyRating=nil
   fluencyVariable=false
   fluencyDisplays=signature
  }
  guard let equivalent=active.map({$0.renderedFps*60/Double(min($0.targetFps,60))}).min() else{return}
  fluencySamples.append(equivalent)
  if fluencySamples.count>5 {fluencySamples.removeFirst()}
  guard fluencySamples.count>=3 else{return}
  let ordered=fluencySamples.sorted()
  let floor=ordered[1]
  fluencyVariable=ordered.last!-ordered[0] >= max(8,ordered[ordered.count/2]*0.18)
  let rating=floor>=60 ? 4:floor>=45 ? 3:floor>=30 ? 2:floor>=20 ? 1:0
  if let old=fluencyRating, rating<old, floor>0, floor >= [0.0,20,30,45,60][old]-2 {return}
  fluencyRating=rating
 }
 @State private var faceOffset=0.0
 @State private var faceAngle=0.0
 @State private var faceScale=1.0
 private static let gpuName=MTLCreateSystemDefaultDevice()?.name

 private var health:(face:String,title:String,color:Color,reason:String,recommendation:String) {
  guard let displays=sample?.displays,!displays.isEmpty else{
   return ("😌","Recopilando datos",.secondary,"Esperando mediciones de dibujo.","Espera a que comience el renderizado.")
  }
  let paused=displays.allSatisfy{$0.paused || ["pantalla completa","ventana maximizada"].contains($0.suspensionReason)}
  if paused{return ("😴","En reposo",.blue,"La animación está pausada.","Reanuda la animación para volver a medir.")}
  if !displays.contains(where:{$0.measurable}) {
   return ("😌","Sin dibujo continuo",.secondary,"No hay visualizadores activos con medición continua.","FPS presentados: sin medición.")
  }
  guard let rating=fluencyRating else{
   return ("😌","Recopilando datos",.secondary,"Esperando mediciones de dibujo.","Espera a que comience el renderizado.")
  }
  if rating==4{return ("😁","Rendimiento excelente",.green,"Dibujo sostenido de alta fluidez.","No necesitas cambiar ningún ajuste.")}
  if rating==3{return ("😌","Rendimiento correcto",.green,"Dibujo sostenido con buena fluidez.","Observa la cadencia si notas tirones.")}
  if rating==2{return ("😟","Rendimiento mejorable",.orange,"La cadencia de dibujo puede mejorar.","Compara los FPS de actualización y dibujo.")}
  if rating==1{return ("😣","Rendimiento bajo",.orange,"La cadencia de dibujo es baja.","Revisa los objetos activos y el motor gráfico.")}
  return ("😞","Rendimiento crítico",.red,"La cadencia de dibujo es crítica o se ha detenido.","Revisa los objetos activos y el motor gráfico.")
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
     if fluencyVariable { Text(L10n.text("La cadencia de dibujo ha variado en las últimas muestras.")).foregroundStyle(.secondary) }
    }
   }
   LabeledContent(L10n.text("Procesamiento de audio"),value:sample.map{L10n.text($0.audioStatus)} ?? "—")
   Text(L10n.text("FPS presentados: sin medición.")).foregroundStyle(.secondary)
  }
  Section(L10n.text("Pantallas")){
   ForEach(Array((sample?.displays ?? []).enumerated()),id:\.offset){entry in
    let display=entry.element
    VStack(alignment:.leading,spacing:3){
     Label(display.name,systemImage:"display")
     Text(String(format:L10n.text("Refresco %d Hz · Objetivo %d FPS · Dibujo %.0f FPS"),display.refreshHz,display.targetFps,display.renderedFps))
      .foregroundStyle(.secondary)
     if display.measurable {
      Text(String(format:L10n.text("Aprovechamiento del objetivo: %.0f%%"),100*display.renderedFps/Double(display.targetFps)))
       .foregroundStyle(.secondary)
     }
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
    Text(L10n.text("La fluidez se valora a partir del dibujo sostenido. El objetivo indica cuánto se aprovecha la frecuencia configurada."))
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
       Date().timeIntervalSince1970-next.timestamp<5 {
     if next.timestamp != sample?.timestamp {trackFluency(next)}
     sample=next
    } else {sample=nil;trackFluency(nil)}
    try? await Task.sleep(nanoseconds:1_000_000_000)
   }
  }
  Section(L10n.text("Desglose de recursos")) { ProcessResources() }
  Section { LiveSessionLog() }
 }
}

private struct ProcessResources: View {
 @State private var summary = "…"
 var body: some View {
  Text(summary).monospacedDigit().textSelection(.enabled).task {
   var previous: (Double,Double,Double)?
   func seconds(_ t:timeval)->Double { Double(t.tv_sec)+Double(t.tv_usec)/1e6 }
   while !Task.isCancelled {
    var usage = rusage()
    let now = ProcessInfo.processInfo.systemUptime
    if getrusage(RUSAGE_SELF,&usage)==0 {
     let user=seconds(usage.ru_utime), system=seconds(usage.ru_stime)
     if let old=previous, now>old.0 {
      let scale=100/(now-old.0)/Double(max(1,ProcessInfo.processInfo.activeProcessorCount))
      let u=(user-old.1)*scale, k=(system-old.2)*scale
      var taskInfo=mach_task_basic_info()
      var count=mach_msg_type_number_t(MemoryLayout<mach_task_basic_info>.size/MemoryLayout<integer_t>.size)
      let capacity=Int(count)
      let result=withUnsafeMutablePointer(to:&taskInfo){ p in
       p.withMemoryRebound(to:integer_t.self,capacity:capacity){
        task_info(mach_task_self_,task_flavor_t(MACH_TASK_BASIC_INFO),$0,&count)
       }
      }
      let memory=result==KERN_SUCCESS ? String(format:"%.1f MiB",Double(taskInfo.resident_size)/1048576) : "—"
      summary=L10n.text("Proceso completo, incluidos los ajustes")+String(format:" · CPU %.1f%% · RAM %@",u+k,memory)
       + "\n" + L10n.text("CPU de usuario")+String(format:" %.1f%% · ",u)+L10n.text("CPU del sistema")+String(format:" %.1f%%",k)
     }
     previous=(now,user,system)
    }
    try? await Task.sleep(nanoseconds:1_000_000_000)
   }
  }
 }
}
