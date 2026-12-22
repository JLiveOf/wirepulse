import SwiftUI
import AppKit

struct TimePulse:Codable {
 let date:Date
 let scene:SceneDocument
 let image:Data?
 static func path(_ config:Configuration)->URL{
  let key=config.storagePrefix.data(using:.utf8)!.base64EncodedString().replacingOccurrences(of:"/",with:"_")
  return FileManager.default.urls(for:.applicationSupportDirectory,in:.userDomainMask)[0].appendingPathComponent("WirePulse/TimePulse/history-"+key+".json")
 }
 static func read(_ config:Configuration)throws->[TimePulse]{
  let url=path(config)
  guard FileManager.default.fileExists(atPath:url.path) else{return []}
  return try JSONDecoder().decode([TimePulse].self,from:Data(contentsOf:url))
 }
 static func record(_ config:Configuration,_ before:SceneDocument,_ next:SceneDocument?,_ image:Data?){
  guard let next,before != next else{return}
  do{
   var versions=try read(config)
   versions.insert(TimePulse(date:Date(),scene:before,image:image),at:0)
   let url=path(config)
   try FileManager.default.createDirectory(at:url.deletingLastPathComponent(),withIntermediateDirectories:true)
   try JSONEncoder().encode(Array(versions.prefix(5))).write(to:url,options:.atomic)
  }catch{NSAlert(error:error).runModal()}
 }
 static func thumbnail(_ window:NSWindow)->Data?{
  guard let cg=CGWindowListCreateImage(.null,.optionIncludingWindow,CGWindowID(window.windowNumber),[.boundsIgnoreFraming,.nominalResolution]) else{return nil}
  let h=max(1,800*cg.height/cg.width)
  guard let ctx=CGContext(data:nil,width:800,height:h,bitsPerComponent:8,bytesPerRow:0,space:CGColorSpaceCreateDeviceRGB(),bitmapInfo:CGImageAlphaInfo.noneSkipLast.rawValue) else{return nil}
  ctx.interpolationQuality = .high
  ctx.draw(cg,in:CGRect(x:0,y:0,width:800,height:h))
  guard let image=ctx.makeImage() else{return nil}
  return NSBitmapImageRep(cgImage:image).representation(using:.jpeg,properties:[.compressionFactor:0.91])
 }
}

struct TimePulseButton:View{
 @ObservedObject var model:SceneEditorModel
 @State private var visible=false
 @State private var history=[TimePulse]()
 @State private var index=0
 @Environment(\.accessibilityReduceMotion) var reduce
 func step(_ delta:Int){
  guard history.indices.contains(index+delta) else{return}
  withAnimation(reduce ? nil:.easeInOut(duration:0.32)){index+=delta}
 }
 var body:some View{
  Button("TimePulse"){
   do{history=try TimePulse.read(model.original);index=0;visible=true}
   catch{NSAlert(error:error).runModal()}
  }.sheet(isPresented:$visible){
   VStack(spacing:18){
    Text("TimePulse").font(.title.bold())
    if history.isEmpty{Text("Guarda un cambio para crear la primera copia.")}
    else{
     Text(history[index].date.formatted(date:.long,time:.shortened))
     ZStack{
      ForEach(history.indices.reversed().map{$0},id:\.self){i in
       ZStack{
        Color.black
        if let data=history[i].image,let image=NSImage(data:data){Image(nsImage:image).resizable().scaledToFit()}
        else{Text("\(history[i].scene.items.count) objetos").foregroundStyle(.white)}
       }.frame(width:580,height:326).clipShape(RoundedRectangle(cornerRadius:12))
        .overlay(RoundedRectangle(cornerRadius:12).stroke(.gray))
        .scaleEffect(1-0.045*CGFloat(i-index)).offset(x:26*CGFloat(i-index),y:24*CGFloat(i-index))
        .opacity(i<index ? 0:1-0.12*Double(i-index))
      }
     }.padding(.bottom,75).padding(.trailing,65)
    }
    HStack{
     Button("↑ Más reciente"){step(-1)}.disabled(index==0).keyboardShortcut(.upArrow,modifiers:[])
     Button("↓ Anterior"){step(1)}.disabled(index+1>=history.count).keyboardShortcut(.downArrow,modifiers:[])
     Spacer()
     Button("Cancelar"){visible=false}.keyboardShortcut(.cancelAction)
     Button("Restaurar en el editor"){
      model.checkpoint();model.selected=nil;model.document=history[index].scene;visible=false
     }.disabled(history.isEmpty).buttonStyle(.borderedProminent)
    }
   }.padding(26).frame(width:715)
  }
 }
}
