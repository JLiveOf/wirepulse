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

extension SceneEditorModel {
 func timeView(){
  guard let viewport=timeViewport else{return}
  let showing=timeState != nil
  timeMesh?.timeMode(showing)
  viewport.input?.isHidden=showing
  let document=viewport.document
  viewport.subviews.filter{$0.identifier?.rawValue=="TimePulse"}.forEach{$0.removeFromSuperview()}
  let duration=timeMotion ? 0.38:0
  if showing{
   for i in versions.indices.reversed() where i>timeIndex {
    guard let data=versions[i].image,let image=NSImage(data:data) else{continue}
    let card=NSImageView(frame:document.frame)
    card.identifier=NSUserInterfaceItemIdentifier("TimePulse");card.image=image;card.imageScaling = .scaleAxesIndependently
    viewport.addSubview(card,positioned:.below,relativeTo:document)
    let depth=CGFloat(i-timeIndex)
    let target=document.frame.insetBy(dx:0.016*depth*document.frame.width,dy:0.016*depth*document.frame.height).offsetBy(dx:0.052*depth*document.frame.width,dy: -0.049*depth*document.frame.height)
    card.alphaValue=0
    NSAnimationContext.runAnimationGroup{ctx in
     ctx.duration=duration;ctx.timingFunction=CAMediaTimingFunction(name:.easeInEaseOut)
     card.animator().frame=target;card.animator().alphaValue=1-0.11*depth
    }
   }
  }
 }
 func timeMove(_ index:Int){
  guard !timeBusy,let current=timeState,index >= -1,index<versions.count else{return}
  timeBusy=true
  DispatchQueue.main.asyncAfter(deadline:.now()+0.05){
   self.timeIndex=index;self.document=index<0 ? current:self.versions[index].scene;self.timeView()
   DispatchQueue.main.asyncAfter(deadline:.now()+0.4){self.timeBusy=false}
  }
 }
 func timeExit(_ accept:Bool){
  guard let current=timeState,!timeBusy else{return}
  let choice=document
  document=current
  if accept{checkpoint();document=choice}
  withAnimation(timeMotion ? .easeInOut(duration:0.35):nil){timeState=nil;timeIndex = -1}
  timeView()
 }
}
struct TimePulseButton:View{
 @ObservedObject var model:SceneEditorModel
 var body:some View{
  Button("TimePulse"){
   do{
    model.versions=try TimePulse.read(model.original)
    model.selected=nil
    withAnimation(.easeInOut(duration:0.35)){model.timeState=model.document}
    model.timeView()
   }catch{NSAlert(error:error).runModal()}
  }
 }
}
struct TimePulsePanel:View{
 @ObservedObject var model:SceneEditorModel
 var body:some View{
  VStack(alignment:.leading,spacing:16){
   Text("TimePulse").font(.title.bold()).foregroundStyle(.yellow)
   if model.timeBusy{ProgressView("Cargando escritorio…")}
   else if model.timeIndex>=0{Text(model.versions[model.timeIndex].date.formatted(date:.long,time:.shortened))}
   else{Text(model.versions.isEmpty ? "Guarda un cambio para crear una instantánea.":"Escritorio actual")}
   Button("↑ Más reciente"){model.timeMove(model.timeIndex-1)}.disabled(model.timeIndex<0).keyboardShortcut(.upArrow,modifiers:[])
   Button("↓ Anterior"){model.timeMove(model.timeIndex+1)}.disabled(model.timeIndex+1>=model.versions.count).keyboardShortcut(.downArrow,modifiers:[])
   Toggle("Animar los escritorios",isOn:$model.timeMotion)
   Button("Restaurar en el editor"){model.timeExit(true)}.disabled(model.timeIndex<0).buttonStyle(.borderedProminent)
   Button("Volver al diseño actual"){model.timeExit(false)}
  }.disabled(model.timeBusy)
 }
}
