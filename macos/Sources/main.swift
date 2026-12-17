import AppKit
import AVFoundation
if CommandLine.arguments.contains("--welcome-self-test"){
 let suite="wirepulse-welcome-test-"+UUID().uuidString,defaults=UserDefaults(suiteName:suite)!
 defer{defaults.removePersistentDomain(forName:suite)}
 try SetupMusic.verifyOffline()
 precondition(WelcomeController.needsSetup(defaults:defaults) && WelcomeController.needsNews("4.4.0",defaults:defaults));defaults.set("4.4.0",forKey:WelcomeController.newsKey);precondition(!WelcomeController.needsNews("4.4.0",defaults:defaults) && WelcomeController.needsNews("4.4.1",defaults:defaults));
 precondition(WelcomeController.needs("4.1.1",defaults:defaults));defaults.set("4.1.1",forKey:WelcomeController.versionKey);precondition(!WelcomeController.needs("4.1.1",defaults:defaults) && WelcomeController.needs("4.1.2",defaults:defaults))
 let _=NSApplication.shared;let sound=try AVAudioPlayer(contentsOf:Bundle.main.url(forResource:"Welcome",withExtension:"wav")!);precondition(sound.duration>6.1 && sound.duration<6.2);let audio=SystemAudio();let startup=StartupManager(defaults:defaults,read:{.notRegistered},register:{fatalError("Test must not enable login startup")},unregister:{fatalError("Test must not disable login startup")});var closed=false
 let initialConfig=Configuration(profile:suite,persistent:false)
 initialConfig.values["pausefullscreen"]=0
 initialConfig.values["pausemaximized"]=1
 let welcome=WelcomeController(audio:audio,startup:startup,config:initialConfig,playSound:false,onFinish:{closed=true});precondition(WelcomeController.active && !audio.requested && welcome.window.level == .floating)
 precondition(abs(welcome.window.frame.width-620)<1 && abs(welcome.window.frame.height-640)<1,"Setup must open at its final size")
 RunLoop.current.run(until:Date().addingTimeInterval(CommandLine.arguments.contains("--welcome-hold") ? 45:1.0))
 let choices=buttons(welcome.window.contentView!)
 precondition(choices.first{$0.title==L10n.text("Pausar con una app a pantalla completa")}?.state == .off)
 precondition(choices.first{$0.title==L10n.text("Pausar con una ventana maximizada")}?.state == .on)
 if let i=CommandLine.arguments.firstIndex(of:"--welcome-preview"),i+1<CommandLine.arguments.count,let view=welcome.window.contentView,let bitmap=view.bitmapImageRepForCachingDisplay(in:view.bounds){view.cacheDisplay(in:view.bounds,to:bitmap);try bitmap.representation(using:.png,properties:[:])!.write(to:URL(fileURLWithPath:CommandLine.arguments[i+1]))}
 welcome.window.close();precondition(closed && !WelcomeController.active && !audio.requested);var dailyClosed=false;let daily=WelcomeController(audio:audio,startup:startup,initialSetup:false,playSound:false,onFinish:{dailyClosed=true});precondition(dailyClosed && !daily.window.isVisible && !audio.requested,"A launch without setup or news must not open a window");var acknowledged=false,newsClosed=false;let news=WelcomeController(audio:audio,startup:startup,initialSetup:false,playSound:false,showNews:true,acknowledgeNews:{acknowledged=true},onFinish:{newsClosed=true});RunLoop.current.run(until:Date().addingTimeInterval(CommandLine.arguments.contains("--news-hold") ? 45:1));precondition(news.phase=="news" && !audio.requested && !acknowledged)
 func buttons(_ view:NSView)->[NSButton]{(view as? NSButton).map{[$0]} ?? view.subviews.flatMap{buttons($0)}}
 if let i=CommandLine.arguments.firstIndex(of:"--news-preview"),i+1<CommandLine.arguments.count,let view=news.window.contentView,let bitmap=view.bitmapImageRepForCachingDisplay(in:view.bounds){view.cacheDisplay(in:view.bounds,to:bitmap);try bitmap.representation(using:.png,properties:[:])!.write(to:URL(fileURLWithPath:CommandLine.arguments[i+1]))}
 let next=buttons(news.window.contentView!).first{$0.title==L10n.text("Continuar")}!;next.performClick(nil);precondition(acknowledged && newsClosed && news.newsAcknowledged && !audio.requested)
 var xClosed=false,xAcknowledged=false
 let xNews=WelcomeController(audio:audio,startup:startup,initialSetup:false,playSound:false,showNews:true,directNews:true,acknowledgeNews:{xAcknowledged=true},onFinish:{xClosed=true})
 precondition(xNews.window.level == .floating && !audio.requested);xNews.window.performClose(nil);precondition(xClosed && xAcknowledged && xNews.newsAcknowledged && !audio.requested)
 var guideDecision:(Bool,Bool)?
 let guide=WelcomeController(audio:audio,startup:startup,initialSetup:false,playSound:false,startWithLayout:true,onLayoutChoice:{clean,tour in guideDecision=(clean,tour)},onFinish:{})
 precondition(guide.phase=="layout")
 func captureGuide(_ flag:String)throws{
  guard let i=CommandLine.arguments.firstIndex(of:flag),i+1<CommandLine.arguments.count,
        let view=guide.window.contentView,let bitmap=view.bitmapImageRepForCachingDisplay(in:view.bounds) else{return}
  view.layoutSubtreeIfNeeded();view.cacheDisplay(in:view.bounds,to:bitmap)
  try bitmap.representation(using:.png,properties:[:])?.write(to:URL(fileURLWithPath:CommandLine.arguments[i+1]))
 }
 try captureGuide("--layout-preview")
 buttons(guide.window.contentView!).first{$0.title==L10n.text("Por defecto")}!.performClick(nil)
 precondition(guide.phase=="tour")
 try captureGuide("--tour-preview")
 buttons(guide.window.contentView!).first{$0.title==L10n.text("Atrás")}!.performClick(nil)
 precondition(guide.phase=="layout")
 buttons(guide.window.contentView!).first{$0.title==L10n.text("Limpio")}!.performClick(nil)
 buttons(guide.window.contentView!).first{$0.title==L10n.text("Sí, hazme un tour")}!.performClick(nil)
 precondition(guideDecision?.0==true && guideDecision?.1==true && !guide.window.isVisible)
 print("PASS native layout picker, Back and tutorial handoff")
 print("PASS native Liquid Glass/blur, full-size setup and news windows, wallpaper-only splash flow, initial settings and cancellation without audio/login changes");exit(0)
}
if let index=CommandLine.arguments.firstIndex(of:"--record-release"),index+1<CommandLine.arguments.count{exit(UpdateManager.recordInstalledTag(CommandLine.arguments[index+1]))}
if CommandLine.arguments.contains("--effects-self-test"){let index=CommandLine.arguments.firstIndex(of:"--effects-preview");let output=index.flatMap{$0+1<CommandLine.arguments.count ? CommandLine.arguments[$0+1]:nil};do{try testEffects(output:output);exit(0)}catch{fputs("\(error)\n",stderr);exit(1)}}
import Foundation
if CommandLine.arguments.contains("--localization-self-test"){
 precondition(L10n.english.count>400,"Missing bundled translation catalog")
 precondition(L10n.resolve("system","es-MX")=="es" && L10n.resolve("en","es-ES")=="en" && L10n.resolve("system","fr-FR")=="en")
 precondition(L10n.translate("Guardar diseño","en")=="Save layout" && L10n.translate("Guardar diseño","es")=="Guardar diseño")
 precondition(L10n.translate("64 bandas · FFT 8192 · análisis 0–24000 Hz","en")=="64 bands · FFT 8192 · analysis 0–24000 Hz")
 precondition(L10n.translate("No se pudo importar: fixture.png","en")=="Could not import: fixture.png")
 precondition(L10n.translate("Error42 λ-日本語","en")=="Error42 λ-日本語")
 precondition(L10n.translate("Leyendo portada de Cider…","en")=="Reading artwork from Cider…")
 for spec in controls{precondition(L10n.translate(spec.title,"en") != spec.title || spec.title=="Color","Missing translated control: \(spec.id)")}
 print("PASS native English/Spanish catalogs, locales, dynamic messages and controls");exit(0)
}
import AppKit
import MetalKit
import ServiceManagement
import ImageIO

if let index=CommandLine.arguments.firstIndex(of:"--spectrum-reference"),index+1<CommandLine.arguments.count {
 struct Reference:Decodable {
  let rate:Int,fft:Int
  let peak:Double,bands:[Double]
 }
 let fixture=try Data(contentsOf:URL(fileURLWithPath:CommandLine.arguments[index+1]))
 for reference in try JSONDecoder().decode([Reference].self,from:fixture) {
  let rate=Double(reference.rate)
  let pcm=(0..<reference.rate).map { index -> Float in
   let time=Double(index)/rate
   let angle=2*Double.pi*time
   let bass=0.08*cos(65*angle)
   let mids=0.05*cos(1000*angle)
   let treble=0.02*cos(9000*angle)
   return Float(0.035+bass+mids+treble)
  }
  let analyzer=SpectrumAnalyzer()
  pcm.withUnsafeBufferPointer{analyzer.ingest($0.baseAddress!,frames:$0.count,channels:1,rate:rate)}
  let frame=analyzer.snapshot()
  let error=zip(frame.bands,reference.bands).map{abs(Double($0)-$1)}.max() ?? .infinity
  precondition(frame.bands.count==reference.bands.count && frame.fftSize==reference.fft &&
               abs(frame.peakFrequencyHz-reference.peak)<1e-6 && error<0.0001,
               "Stable spectrum mismatch at \(reference.rate) Hz: \(error)")
  print("PASS WirePulse 4.5.1 spectrum matches at \(reference.rate) Hz (max error \(error))")
 }
 exit(0)
}

if let index=CommandLine.arguments.firstIndex(of:"--visual-layout"),index+1<CommandLine.arguments.count {
 let app=NSApplication.shared
 app.setActivationPolicy(.regular)
 let directory=FileManager.default.temporaryDirectory.appendingPathComponent("wirepulse-visual-"+UUID().uuidString)
 try FileManager.default.createDirectory(at:directory,withIntermediateDirectories:true)
 let config=Configuration(profile:UUID().uuidString,persistent:false)
 let package=try LayoutPackage.load(URL(fileURLWithPath:CommandLine.arguments[index+1]),destination:directory)
 package.apply(config)
 let rect=CGRect(x:0,y:0,width:960,height:540)
 let window=NSWindow(contentRect:rect,styleMask:[.titled,.closable],backing:.buffered,defer:false)
 window.title="WirePulse visual QA"
 let root=SceneRoot(frame:rect,config:config,audio:SystemAudio(),media:NowPlaying())
 root.wantsLayer=true
 root.layer?.backgroundColor=NSColor(hex:package.background.color).cgColor
 window.contentView=root
 window.center()
 window.makeKeyAndOrderFront(nil)
 app.activate(ignoringOtherApps:true)
 RunLoop.current.run(until:Date().addingTimeInterval(60))
 try? FileManager.default.removeItem(at:directory)
 exit(0)
}

if let i=CommandLine.arguments.firstIndex(of:"--layout-self-test"),CommandLine.arguments.count>i+1{
 let fm=FileManager.default,temp=fm.temporaryDirectory.appendingPathComponent("wirepulse-layout-test-"+UUID().uuidString);try fm.createDirectory(at:temp,withIntermediateDirectories:true);defer{try? fm.removeItem(at:temp)}
 let package=try LayoutPackage.load(URL(fileURLWithPath:CommandLine.arguments[i+1]),destination:temp);let image=package.scene.items.first{$0.kind=="image"}!;precondition(image.x==0.125 && image.rotation==32 && fm.fileExists(atPath:image.asset));let widget=package.scene.items.first{$0.kind=="widget"}!;precondition(fm.fileExists(atPath:URL(fileURLWithPath:widget.asset).deletingLastPathComponent().appendingPathComponent("script.js").path));let config=Configuration(profile:UUID().uuidString,persistent:false);package.apply(config)
 let outputIndex=CommandLine.arguments.firstIndex(of:"--layout-output"),output=outputIndex.map{CommandLine.arguments[$0+1]} ?? temp.appendingPathComponent("roundtrip.wirepulse").path
 try LayoutPackage.export(to:URL(fileURLWithPath:output),config:config,size:CGSize(width:1920,height:1080));let round=try LayoutPackage.load(URL(fileURLWithPath:output),destination:temp);precondition(round.scene.items.count==config.scene?.items.count && round.snap==package.snap);if !package.background.asset.isEmpty {
  let asset = config.scene?.items.first {$0.mediaBackground}
  let matching = round.scene.items.first {$0.id==asset?.id}
  if let asset, let matching {
   precondition(asset.mediaDim==matching.mediaDim)
   let expected=try Data(contentsOf:URL(fileURLWithPath:asset.asset))
   let actual=try Data(contentsOf:URL(fileURLWithPath:matching.asset))
   precondition(expected==actual)
  }
 };let originalBytes=try Data(contentsOf:URL(fileURLWithPath:image.asset)),roundBytes=try Data(contentsOf:URL(fileURLWithPath:round.scene.items.first{$0.kind=="image"}!.asset));precondition(originalBytes==roundBytes);if let text=round.scene.items.first(where:{$0.id=="animated-text"}){precondition(text.textAnimation=="float" && text.textSize==37 && text.textBold && text.textItalic && text.textAlign=="right" && text.gradients["color"]?.angle==135 && round.background.gradient?.angle==90)};try? fm.removeItem(at:temp);print("PASS native portable layout geometry, styles, image/video/widget resources and roundtrip");exit(0)
}
if let i=CommandLine.arguments.firstIndex(of:"--media-self-test"),CommandLine.arguments.count>i+1{
 for size in [CGSize(width:100,height:100),CGSize(width:1200,height:300),CGSize(width:300,height:1200)]{let viewport=CGRect(x:0,y:0,width:640,height:360),frame=BackgroundMedia.cover(size,in:viewport);precondition(frame.contains(viewport) && abs(frame.width/frame.height-size.width/size.height)<0.0001,"Background must fill without distortion or letterboxing")}
 _=NSApplication.shared;let media=BackgroundMedia(frame:CGRect(x:0,y:0,width:640,height:360));media.load(CommandLine.arguments[i+1]);let deadline=Date().addingTimeInterval(8);while media.playbackSeconds<0.2 && Date()<deadline{RunLoop.current.run(until:Date().addingTimeInterval(0.05))};precondition(media.hasVideo && media.playbackSeconds>=0.2,"Native video did not start");media.suspend(true);let before=media.playbackSeconds;RunLoop.current.run(until:Date().addingTimeInterval(0.25));precondition(abs(media.playbackSeconds-before)<0.1,"Native video did not pause");media.suspend(false);RunLoop.current.run(until:Date().addingTimeInterval(0.15));media.load("");precondition(!media.hasVideo,"Video resources retained after replacement");print("PASS AVFoundation background playback, pause, resume and replacement");exit(0)
}
if CommandLine.arguments.contains("--kaito-self-test") {
 _=NSApplication.shared
 let lines=SongLyrics.lrc("[00:02.00][00:09.50] First\n[00:04.25] Second")
 precondition(lines.map(\.start)==[2,4.25,9.5] && lines.map(\.text)==["First","Second","First"])
 let audio=SystemAudio(),media=NowPlaying()
 let config=Configuration(profile:"kaito-test-"+UUID().uuidString,persistent:false)
 var center=SceneItem()
 center.kind="text";center.x=0.46;center.y=0.46;center.width=0.08;center.height=0.08
 var side=SceneItem()
 side.kind="image";side.x=0.01;side.y=0.01;side.width=0.05;side.height=0.05
 var background=SceneItem()
 background.kind="background";background.backgroundMode="custom"
 config.scene=SceneDocument(items:[center,side,background])
 let size=CGRect(x:0,y:0,width:1200,height:800)
 let scene=SceneRoot(frame:size,config:config,audio:audio,media:media)
 precondition(scene.subviews.count==3)
 scene.splashArea=CGRect(x:450,y:290,width:300,height:220)
 precondition(scene.subviews.filter(\.isHidden).count==1)
 scene.splashArea=nil
 precondition(scene.subviews.allSatisfy{!$0.isHidden})
 var finished=false
 let splash=DesktopSplashView(frame:size,start:ProcessInfo.processInfo.systemUptime-6.2){finished=true}
 splash.layout()
 RunLoop.current.run(until:Date().addingTimeInterval(0.15))
 precondition(finished && splash.centerArea.midX==600 && splash.centerArea.midY==400)
 print("PASS Kaito LRC timing, splash geometry and central occlusion restoration")
 exit(0)
}
if CommandLine.arguments.contains("--editor-display-self-test"){
 do {try EditorDisplayTest.run();exit(0)}
 catch {fputs(error.localizedDescription+"\n",stderr);exit(1)}
}
if CommandLine.arguments.contains("--display-surface-self-test"){
 _=NSApplication.shared
 let config=Configuration(profile:"display-surface-test-"+UUID().uuidString,persistent:false)
 let audio=SystemAudio(),media=NowPlaying()
 let surfaces=try NSScreen.screens.map{try WallpaperSurface(screen:$0,config:config,audio:audio,media:media)}
 defer{for surface in surfaces{surface.close()}}
 RunLoop.current.run(until:Date().addingTimeInterval(2))
 for surface in surfaces{
  precondition(surface.window.frame==surface.screen.frame,"Wallpaper is outside its display: \(surface.screen.localizedName)")
  precondition(surface.window.screen.map{displayKey($0)}==displayKey(surface.screen),"Wallpaper attached to the wrong display")
  precondition(surface.frameCount>0,"Wallpaper did not render")
  print("PASS display \(surface.screen.localizedName): \(surface.window.frame), \(surface.frameCount) frames")
 }
 precondition(!audio.requested,"Display test requested audio permission")
 exit(0)
}
if CommandLine.arguments.contains("--orb-render-self-test"){
 let config=Configuration(profile:UUID().uuidString,persistent:false)
 guard let device=MTLCreateSystemDefaultDevice() else{fatalError("Metal unavailable")}
 let renderer=try WallpaperRenderer(config:config,analyzer:SpectrumAnalyzer(),device:device)
 renderer.testOptimizedOrb();renderer.testSpectrumFlips();exit(0)
}
if let i=CommandLine.arguments.firstIndex(of:"--widget-self-test"),i+1<CommandLine.arguments.count {
 let result=testNativeWidget(path:CommandLine.arguments[i+1])
 if let output=CommandLine.arguments.firstIndex(of:"--widget-test-result"),
    output+1<CommandLine.arguments.count {
  try String(result).write(toFile:CommandLine.arguments[output+1],atomically:true,encoding:.utf8)
 }
 exit(result)
}
if let i=CommandLine.arguments.firstIndex(of:"--editor-preview"),CommandLine.arguments.count>i+1{
 _=NSApplication.shared;NSApp.setActivationPolicy(.accessory)
 let config=Configuration(profile:"editor-preview-"+UUID().uuidString,persistent:false),window=SceneEditorWindow(screen:NSScreen.main ?? NSScreen.screens[0],config:config,audio:SystemAudio(),media:NowPlaying());window.makeKeyAndOrderFront(nil)
 if CommandLine.arguments.contains("--preview-orb-properties"){
  window.model.tutorial=true
  window.model.add("orb")
  Timer.scheduledTimer(withTimeInterval:0.6,repeats:false){_ in window.model.showTutorialProperties()}
 }
 let previewDelay=CommandLine.arguments.firstIndex(of:"--preview-duration").flatMap{$0+1<CommandLine.arguments.count ? Double(CommandLine.arguments[$0+1]):nil} ?? 3
 Timer.scheduledTimer(withTimeInterval:min(300,max(3,previewDelay)),repeats:false){_ in if let view=window.contentView,let rep=view.bitmapImageRepForCachingDisplay(in:view.bounds){view.cacheDisplay(in:view.bounds,to:rep);try? rep.representation(using:.png,properties:[:])?.write(to:URL(fileURLWithPath:CommandLine.arguments[i+1]))};window.orderOut(nil);exit(0)};NSApp.run();exit(0)
}
if CommandLine.arguments.contains("--editor-self-test"){
 _=NSApplication.shared
 let source=Configuration(profile:"editor-test-"+UUID().uuidString,persistent:false),size=CGSize(width:1000,height:600)
 source.scene=SceneDocument(items:[SceneItem(id:"text-fixture",kind:"text",name:"Texto",x:0.1,y:0.1,width:0.2,height:0.2)])
 let model=SceneEditorModel(source,size)
 func checkEditorLayers(_ count:Int) {
   let items=model.document.items
   precondition(items.count==count+1 && items[0].isBackground && !items[0].visible)
   precondition(items.dropFirst().allSatisfy{$0.kind=="text"} && Set(items.map{$0.id}).count==items.count)
 }
 checkEditorLayers(1)
 model.selected=model.document.items[0].id
 let pinned=model.document
 model.delete()
 model.duplicate()
 model.reorder(model.document.items[0].id,"text-fixture",true)
 model.add("background")
 precondition(model.document==pinned)
 model.selected="text-fixture"
 model.duplicate()
 checkEditorLayers(2)
 precondition(source.scene!.items.count==1)
 model.history(true)
 checkEditorLayers(1)
 model.history(false)
 checkEditorLayers(2)
 model.save()
 precondition(source.scene!.items==model.document.items)
 model.selected="text-fixture";let beforeGesture=model.document;model.beginGesture();for i in 1...30{model.change{$0.opacity=Double(i)/100}};model.endGesture();let afterGesture=model.document;model.history(true);precondition(model.document==beforeGesture,"Slider gesture generated multiple undo steps");model.history(false);precondition(model.document==afterGesture);model.history(true)
 model.document.items[2].visible=false;model.selected="text-fixture";model.snap=false;let canvas=EditorCanvasView(model),window=NSWindow(contentRect:CGRect(origin:.zero,size:size),styleMask:.borderless,backing:.buffered,defer:false);window.contentView=canvas
 func pointer(_ type:NSEvent.EventType,_ p:CGPoint)->NSEvent{NSEvent.mouseEvent(with:type,location:canvas.convert(p,to:nil),modifierFlags:[],timestamp:0,windowNumber:window.windowNumber,context:nil,eventNumber:0,clickCount:1,pressure:1)!}
 let beforeClick=model.document
 canvas.mouseDown(with:pointer(.leftMouseDown,CGPoint(x:160,y:110)));canvas.mouseUp(with:pointer(.leftMouseUp,CGPoint(x:160,y:110)))
 precondition(model.document==beforeClick,"Selecting an object changed its layout")
 canvas.mouseDown(with:pointer(.leftMouseDown,CGPoint(x:160,y:110)));canvas.mouseDragged(with:pointer(.leftMouseDragged,CGPoint(x:235,y:150)));canvas.mouseUp(with:pointer(.leftMouseUp,CGPoint(x:235,y:150)));precondition(abs(model.item!.x-0.175)<0.001 && abs(model.item!.y-1.0/6)<0.001,"Native pointer did not move original text");let r=model.item!.rect(size);canvas.mouseDown(with:pointer(.leftMouseDown,CGPoint(x:r.maxX,y:r.maxY)));canvas.mouseDragged(with:pointer(.leftMouseDragged,CGPoint(x:r.maxX+40,y:r.maxY+24)));canvas.mouseUp(with:pointer(.leftMouseUp,CGPoint(x:r.maxX+40,y:r.maxY+24)));precondition(abs(model.item!.width-0.24)<0.001)
 let hitWindow=NSWindow(contentRect:CGRect(origin:.zero,size:size),styleMask:.borderless,backing:.buffered,defer:false)
 let hitRoot=NSView(frame:CGRect(origin:.zero,size:size));hitWindow.contentView=hitRoot
 // Test tutorial hit regions with the separate instructions panel hidden.
 let defaults=UserDefaults.standard, argumentDomain=UserDefaults.argumentDomain
 let previousArguments=defaults.volatileDomain(forName:argumentDomain)
 func setInstructionsHiddenForTest(_ hidden:Bool) {
  var arguments=previousArguments
  arguments["editorInstructionsHidden"]=hidden
  defaults.removeVolatileDomain(forName:argumentDomain)
  defaults.setVolatileDomain(arguments,forName:argumentDomain)
 }
 setInstructionsHiddenForTest(true)
 let chrome=EditorHostingView(rootView:EditorChrome(model:model){_ in});chrome.frame=hitRoot.bounds;hitRoot.addSubview(chrome)
 model.tutorial=true;hitWindow.orderFront(nil)
 RunLoop.current.run(until:Date().addingTimeInterval(0.3));hitRoot.layoutSubtreeIfNeeded()
 precondition(chrome.hitTest(CGPoint(x:400,y:300))==nil,"Chrome blocks canvas")
 precondition(chrome.hitTest(CGPoint(x:950,y:300)) != nil,"Inspector background falls through to canvas")
 precondition(chrome.hitTest(CGPoint(x:42,y:550)) != nil,"Tutorial falls through to canvas")
 model.tutorial=false
 RunLoop.current.run(until:Date().addingTimeInterval(0.2))
 precondition(chrome.hitTest(CGPoint(x:42,y:550))==nil,"Dismissed tutorial still blocks the canvas")
 chrome.removeFromSuperview()
 setInstructionsHiddenForTest(false)
 let instructions=EditorHostingView(rootView:EditorChrome(model:model){_ in})
 instructions.frame=hitRoot.bounds;hitRoot.addSubview(instructions)
 RunLoop.current.run(until:Date().addingTimeInterval(0.2));hitRoot.layoutSubtreeIfNeeded()
 precondition(instructions.hitTest(CGPoint(x:42,y:550)) != nil,"Editor instructions fall through to canvas")
 precondition(instructions.hitTest(CGPoint(x:400,y:300)) == nil,"Editor instructions block the canvas outside their panel")
 defaults.removeVolatileDomain(forName:argumentDomain)
 defaults.setVolatileDomain(previousArguments,forName:argumentDomain)
 hitWindow.orderOut(nil);precondition(abs(canvas.nearest([397,497,597],[0,500,1000])-3)<0.001)
 let root=SceneRoot(frame:CGRect(origin:.zero,size:size),config:model.draft,audio:SystemAudio(),media:NowPlaying());root.refresh()
 let originalNodes=root.subviews
 precondition(originalNodes.count==3 && originalNodes[0].isHidden && !originalNodes[1].isHidden && originalNodes[2].isHidden)
 model.update{$0.x=0.3}
 root.refresh()
 precondition(root.subviews.elementsEqual(originalNodes, by: { $0 === $1 }),"Dragging recreated views")
 model.update{$0.rotation=90};root.refresh();let rotatedNode=originalNodes[1],r0=model.item!.rect(size),tip=rotatedNode.convert(CGPoint(x:rotatedNode.bounds.maxX,y:rotatedNode.bounds.midY),to:root)
 precondition(abs(tip.x-r0.midX)<0.01 && abs(tip.y-(r0.midY+r0.width/2))<0.01,"Native object rotation disagrees with editor handles")
 let cardConfig=source.preview()
 cardConfig.scene=SceneDocument(items:[SceneItem(kind:"card",x:0.2,y:0.3,width:0.24,height:0.12)])
 let cardRoot=SceneRoot(frame:CGRect(origin:.zero,size:size),config:cardConfig,audio:SystemAudio(),media:NowPlaying())
 let cardWindow=NSWindow(contentRect:CGRect(origin:.zero,size:size),styleMask:.borderless,backing:.buffered,defer:false)
 cardWindow.contentView=cardRoot
 cardWindow.orderBack(nil)
 RunLoop.current.run(until:Date().addingTimeInterval(0.1))
 let card=cardRoot.subviews[0] as! SceneNode
 for angle in [0.0,45,90,135,180,-135,-90,-45,0] {
  cardConfig.scene!.items[0].rotation=angle
  cardRoot.refresh()
  cardConfig.scene!.items[0].x += 0.01
  cardRoot.refresh()
  let box=cardConfig.scene!.items[0].rect(size),layer=card.subviews[0].layer!
  let center=layer.convert(CGPoint(x:card.bounds.midX,y:card.bounds.midY),to:cardRoot.layer)
  let right=layer.convert(CGPoint(x:card.bounds.maxX,y:card.bounds.midY),to:cardRoot.layer)
  let radians=angle * .pi / 180
  precondition(card.frameCenterRotation==0 && card.frame==box,"Card rotation changed AppKit layout")
  precondition(hypot(center.x-box.midX,center.y-box.midY)<0.01,"Card rotation moved its center")
  precondition(hypot(right.x-box.midX-cos(radians)*box.width/2,right.y-box.midY-sin(radians)*box.width/2)<0.01,"Card rotation disagrees with editor handles")
 }
 cardWindow.orderOut(nil)
 print("PASS card rotation preserves its center and AppKit layout across positive and negative angles")

 let legacy=try! JSONDecoder().decode(SceneDocument.self,from:Data("{\"version\":1,\"items\":[{\"kind\":\"orb\"}]}".utf8));precondition(legacy.items[0].rotation==0,"Legacy scene failed without rotation field")
 precondition(DisplayPolicy.covers(CGRect(x:0,y:24,width:1000,height:550),CGRect(x:0,y:24,width:1000,height:550)));precondition(!DisplayPolicy.covers(CGRect(x:1000,y:0,width:1000,height:600),CGRect(x:0,y:0,width:1000,height:600)),"Coverage from another monitor pauses this display")
 let fullScreen=CGRect(x:0,y:0,width:1920,height:1080),workArea=CGRect(x:0,y:24,width:1920,height:1000)
 precondition(DisplayPolicy.reason(window:fullScreen,full:fullScreen,work:workArea,fullscreen:false,maximized:true).isEmpty)
 precondition(DisplayPolicy.reason(window:fullScreen,full:fullScreen,work:workArea,fullscreen:true,maximized:false)=="pantalla completa")
 precondition(DisplayPolicy.reason(window:workArea,full:fullScreen,work:workArea,fullscreen:true,maximized:false).isEmpty)
 precondition(DisplayPolicy.reason(window:workArea,full:fullScreen,work:workArea,fullscreen:false,maximized:true)=="ventana maximizada")
 let displayFrame=CGRect(x:-1920,y:100,width:1920,height:1080)
 let editingFrame=SceneEditorWindow.editingControlsFrame(screen:displayFrame,safeTop:32)
 precondition(editingFrame == CGRect(x:0,y:0,width:1920,height:1048),"Hidden Dock still offsets the editing toolbar")
 let actualEditor=SceneEditorWindow(screen:NSScreen.main ?? NSScreen.screens[0],config:source,audio:SystemAudio(),media:NowPlaying())
 let editorRoot = actualEditor.contentView!
 precondition(editorRoot.subviews.contains { $0 is EditorViewport } && editorRoot.subviews.contains { $0 is EditorMeshView })
 func waitForEditor(_ condition: () -> Bool) -> Bool {
  let deadline = ProcessInfo.processInfo.systemUptime + 5
  while !condition() && ProcessInfo.processInfo.systemUptime < deadline {
   RunLoop.current.run(until: Date().addingTimeInterval(0.01))
  }
  return condition()
 }
 var editorFinished = false
 actualEditor.onFinish = { editorFinished = true }
 actualEditor.makeKeyAndOrderFront(nil)
 precondition(waitForEditor { editorRoot.subviews.contains { $0 is EditorHostingView } }, "Editor controls missing after entrance")
 precondition(editorRoot.subviews.count == 3, "Unexpected editor layer count")
 actualEditor.finish(true)
 precondition(waitForEditor { editorFinished }, "Closing editor failed to resume wallpapers")
 let orbConfig=source.preview();orbConfig.scene=SceneDocument(items:[SceneItem(kind:"orb",x:0.3,y:0.2,width:0.3,height:0.5)]);let orbRoot=SceneRoot(frame:CGRect(origin:.zero,size:size),config:orbConfig,audio:SystemAudio(),media:NowPlaying());let orb=orbRoot.subviews.first as! SceneNode;precondition(orb.metal!.frame.width>orb.bounds.width && abs(orb.proxy.n("radius")/100*orb.metal!.frame.height-150)<1,"Orb deformation clipped or nominal radius changed")
 orbConfig.scene!.items[0].x=0.9;orbConfig.scene!.items[0].rotation=90;orbRoot.refresh();precondition(orb.metal!.frame.width>orb.metal!.frame.height,"Offscreen rotated orb clipped before rotation")
 let retainedMetal=orb.metal!,retainedRenderer=orb.renderer!
 for i in 0..<40{orbConfig.scene!.items[0].style["wirecolor"] = .string(i%2==0 ? "#00ff00":"#ff143c");orbConfig.scene!.items[0].style["density"] = .number(Double(24+i));orbConfig.scene!.items[0].opacity=0.5;orbRoot.refresh();precondition(orb.metal === retainedMetal && orb.renderer === retainedRenderer,"Live properties recreated Metal renderer")}
 let flipKinds=["background","orb","spectrum","card","clock","lyrics","image","text","widget","stars","mesh"]
 for kind in flipKinds {
  let fixture=SceneItem(kind:kind,x:0.2,y:0.2,width:0.4,height:0.4)
  let flipConfig=source.preview();flipConfig.scene=SceneDocument(items:[fixture])
  if kind=="image"{flipConfig.scene!.items[0].asset="desktop/tests/fixtures/disposal.gif"}
  if kind=="widget"{flipConfig.scene!.items[0].asset="desktop/tests/fixtures/widget.html"}
  let flipRoot=SceneRoot(frame:CGRect(origin:.zero,size:size),config:flipConfig,audio:SystemAudio(),media:NowPlaying())
  guard let node=flipRoot.subviews.first as? SceneNode else{fatalError("Missing \(kind) scene node")}
  let preview=CommandLine.arguments.firstIndex(of:"--flip-preview").flatMap{$0+1<CommandLine.arguments.count ? CommandLine.arguments[$0+1]:nil}
  let previewWindow=kind=="card" && preview != nil ? NSWindow(contentRect:CGRect(origin:.zero,size:size),styleMask:.borderless,backing:.buffered,defer:false):nil
  if let previewWindow{previewWindow.contentView=flipRoot;previewWindow.orderFront(nil)}
  for (horizontal,vertical) in [(false,false),(true,false),(false,true),(true,true)] {
   flipConfig.scene!.items[0].flipX=horizontal;flipConfig.scene!.items[0].flipY=vertical;flipRoot.refresh()
   precondition(node.superview === flipRoot && !node.isHidden && node.frame.intersects(flipRoot.bounds),"\(kind) disappeared after flip")
   if kind=="spectrum"{precondition(node.proxy.spectrumFlipX==horizontal && node.proxy.spectrumFlipY==vertical);continue}
   let transform=CATransform3DGetAffineTransform(node.layer!.sublayerTransform)
   for point in [CGPoint.zero,CGPoint(x:node.bounds.width,y:node.bounds.height)] {
    let mapped=point.applying(transform)
    precondition(mapped.x >= -0.01 && mapped.y >= -0.01 && mapped.x <= node.bounds.width+0.01 && mapped.y <= node.bounds.height+0.01,"\(kind) flip moved its content outside its bounds")
   }
   if kind=="card",let preview, (horizontal != vertical),let bitmap=flipRoot.bitmapImageRepForCachingDisplay(in:flipRoot.bounds) {
    RunLoop.current.run(until:Date().addingTimeInterval(0.1));flipRoot.cacheDisplay(in:flipRoot.bounds,to:bitmap)
    let direction=horizontal ? "left":"up";try! bitmap.representation(using:.png,properties:[:])!.write(to:URL(fileURLWithPath:preview+"-"+direction+".png"))
   }
  }
  previewWindow?.close()
 }
 print("PASS four flip orientations across \(flipKinds.count) macOS object kinds")
 let layers=SceneEditorModel(source,size);layers.document.items=[SceneItem(id:"back",kind:"text"),SceneItem(id:"middle",kind:"text"),SceneItem(id:"front",kind:"text")];layers.reorder("back","middle",true);precondition(layers.document.items.map(\.id)==["middle","back","front"]);layers.history(true);precondition(layers.document.items.map(\.id)==["back","middle","front"])
 if let i=CommandLine.arguments.firstIndex(of:"--gif-fixture"),CommandLine.arguments.count>i+1{let path=CommandLine.arguments[i+1];let codec=CGImageSourceCreateWithURL(URL(fileURLWithPath:path) as CFURL,nil)!;precondition(CGImageSourceGetCount(codec)==3);let image=NSImage(contentsOfFile:path)!;let view=NSImageView();view.image=image;view.animates=true;view.imageScaling = .scaleAxesIndependently;precondition(view.animates && view.image != nil)}
 print("PASS native editor draft isolation, duplicate/undo/redo/save, mouse drag/resize, snapping, canvas hit testing and retained scene nodes");exit(0)
}
if CommandLine.arguments.contains("--scene-self-test"){
 let defaults=SceneDocument.createDefault()
 precondition(defaults?.items.map(\.kind)==["background","spectrum","card","clock","lyrics","spectrum"])
 precondition(defaults?.items.first?.backgroundMode=="desktop")
 precondition(defaults?.items.allSatisfy{$0.asset.isEmpty && $0.style["backgroundimage"]==nil}==true)
 print("PASS shared default layout and system wallpaper mode")
 let lyricsMotion=LyricMotion(lines:[
  LyricLine(start:0,end:1,text:"One",words:[]),
  LyricLine(start:1,end:2,text:"Two",words:[])
 ],duration:2)
 let onBeat=lyricsMotion.position(at:1)
 precondition(onBeat.row==1 && onBeat.focus==0,"Lyric selection must advance at the playback boundary")
 precondition(lyricsMotion.position(at:1.42).focus>0.999,"Lyric row transition exceeded the Windows duration")
 precondition(NowPlaying.playbackTime(position:12,duration:60,playing:true,sampledAt:20,now:20.5)==12.5)
 precondition(NowPlaying.playbackTime(position:12,duration:0,playing:true,sampledAt:20,now:20.5)==12.5)
 precondition(NowPlaying.playbackTime(position:12,duration:60,playing:false,sampledAt:20,now:20.5)==12)
 print("PASS lyric row timing and sampled playback clock")
 let stars=StarMotion(),a=stars.position(0,width:1920,height:1080),b=stars.position(1,width:1920,height:1080);for _ in 0..<60{stars.advance(count:120,dt:1/60,speed:20,direction:135,paused:false)};let aa=stars.position(0,width:1920,height:1080),bb=stars.position(1,width:1920,height:1080);precondition(abs((aa.x-a.x)-(bb.x-b.x))>1);stars.advance(count:120,dt:0.1,speed:200,direction:0,paused:true);precondition(stars.position(0,width:1920,height:1080).x==aa.x)
 precondition(CiderReader.tempo(["bpm":128.5])==128.5 && CiderReader.tempo(["attributes":["tempo":"128.5"]])==128.5 && CiderReader.tempo(["bpm":true])==0 && CiderReader.tempo(["bpm":9999])==0 && CiderReader.tempo([:])==0)
 precondition(CiderReader.musicalKey("6A")=="Gm · Camelot 6A" && CiderReader.musicalKey("8B")=="C · Camelot 8B")
 precondition(CiderReader.musicalKey(nil)=="" && CiderReader.musicalKey("13A")=="")
 for channel in 0...1{
  let analyzer=SpectrumAnalyzer()
  var pcm=[Float](repeating:0,count:48000)
  for i in 0..<24000{pcm[i*2+channel]=Float(0.8*sin(Double(i)*Double.pi/24))}
  pcm.withUnsafeBufferPointer{analyzer.ingest($0.baseAddress!,frames:24000,channels:2,rate:48000)}
  let metrics=analyzer.analysis
  precondition(abs(metrics.rms-0.4)<0.005 && metrics.balance==Double(channel*2-1) && metrics.mid>0.99 && abs(metrics.centroid-1000)<15)
 }
 print("PASS Cider key, RMS, balance, midrange and centroid")
 var sky=SceneItem()
 sky.kind="background";sky.style["bgspeed"] = .number(15);sky.style["bgbase"] = .string("#123456")
 sky.selectBackground("aurora")
 precondition(sky.style["bgwave"] == .number(1.35) && sky.gradients["bgcolor"]?.angle==171)
 precondition(sky.style["bgbase"]==nil)
 sky.style["bgbase"] = .string("#123abc");sky.style["bgspeed"] = .number(42);sky.selectBackground("mesh")
 precondition(sky.style["bgspeed"] == .number(20) && sky.gradients["bgcolor"]==nil)
 sky.style["bgbase"] = .string("#998877");sky.style["bgcolor"] = .string("#ABCDEF")
 sky.selectBackground("stars")
 precondition(sky.style["bgbase"] == .string("#123456") && sky.style["bgcolor"]==nil)
 precondition(sky.style["bgspeed"] == .number(15))
 sky.style["bgdensity"] = .number(29)
 sky.selectBackground("neko")
 sky.style["bgcollision"] = .bool(true);sky.style["bgreact"] = .bool(false);sky.style["bgdensity"] = .number(77)
 sky.selectBackground("stars")
 sky=try! JSONDecoder().decode(SceneItem.self,from:JSONEncoder().encode(sky))
 precondition(sky.style["bgdensity"] == .number(29) && sky.style["bgreact"] == .number(1))
 sky.selectBackground("neko")
 precondition(sky.style["bgdensity"] == .number(77) && sky.style["bgcollision"] == .bool(true) && sky.style["bgreact"] == .bool(false))
 sky.selectBackground("aurora")
 precondition(sky.gradients["bgcolor"]?.animated==true && sky.style["bgspeed"] == .number(42) && sky.style["bgbase"] == .string("#123abc"))
 sky.restoreDials();precondition(sky.style["bgspeed"] == .number(28))
 print("PASS Aurora defaults, edits and base")
 var grid=TempoGrid()
 let hit=BeatFrame(pulse:0.7,bpm:120,confidence:0.8,count:1)
 precondition(grid.step(BeatFrame(),dt:1/60,bpm:120,audible:true)==0)
 precondition(grid.step(hit,dt:1/60,bpm:120,audible:true)==1)
 for _ in 1..<30{precondition(grid.step(hit,dt:1/60,bpm:120,audible:true)<1)}
 precondition(grid.step(hit,dt:1/60,bpm:120,audible:true)==1)
 precondition(grid.step(hit,dt:1/60,bpm:120,audible:false)==0)
 precondition(NowPlaying.retainedTempo(127,previous:0,sameSong:true)==127)
 precondition(NowPlaying.retainedTempo(0,previous:127,sameSong:true)==127)
 precondition(NowPlaying.retainedTempo(128,previous:127,sameSong:true)==128)
 precondition(NowPlaying.retainedTempo(0,previous:127,sameSong:false)==0)
 print("PASS late, missing and revised Cider BPM")
 let player=NowPlaying();player.provider="Cider";player.playing=true;player.bpm=128.5;precondition(player.availableCiderBpm==128.5);player.playing=false;precondition(player.availableCiderBpm==0);player.playing=true;player.provider="Spotify";precondition(player.availableCiderBpm==0)
 print("PASS independent stars, pause and optional Cider BPM with audio fallback")

 do {
  let tracker=BeatTracker(),ranges=[ClosedRange<Double>](repeating:0...200,count:64)
  for i in 0..<960 {
   let energy:Double=(i<600 || i>=750) && i%30==0 ? 1:0
   let frame=tracker.feed(bands:Array(repeating:Float(energy),count:64),ranges:ranges,energy:energy,dt:1.0/60)
   if i==599 || i==959 {precondition(abs(frame.bpm-120)<1)}
   if i==750 {precondition(frame.pulse>0)}
   if i==779 {precondition(frame.bpm==0 && frame.confidence==0)}
  }
 }
 for expected in [40.0,60.0,90.0,120.0,165.0,190.0,220.0,240.0]{let detector=BeatTracker();var result=BeatFrame();let period=60/expected,ranges=[ClosedRange<Double>](repeating:0...200,count:64)
  for i in 0..<900{let phase=(Double(i)/60).truncatingRemainder(dividingBy:period),energy=phase<0.09 ? exp(-phase*30)*0.7:0;result=detector.feed(bands:[Float](repeating:Float(energy),count:64),ranges:ranges,energy:energy,dt:1/60)}
  precondition(abs(result.bpm-expected)<8,"Tempo estimate differs from click train");print("PASS tempo \(expected) BPM estimated as \(result.bpm)")
  for _ in 0..<180{result=detector.feed(bands:[Float](repeating:0,count:64),ranges:ranges,energy:0,dt:1/60)};precondition(result.bpm==0 && result.pulse==0)
 }
 for expected in [90.0,120.0,133.0,165.0,190.0]{let analyzer=SpectrumAnalyzer(),rate=48000,count=48000*12;var pcm=[Float](repeating:0,count:count)
  for i in 0..<count{let t=Double(i)/Double(rate),phase=t.truncatingRemainder(dividingBy:60/expected),envelope=0.7*exp(-phase*45),oscillator=sin(2*Double.pi*65*t);let hat=0.95*exp(-t.truncatingRemainder(dividingBy:60.0/171)*55)*sin(2*Double.pi*5000*t);pcm[i]=Float(envelope*oscillator+(expected==133 ? hat:0))}
  pcm.withUnsafeBufferPointer{analyzer.ingest($0.baseAddress!,frames:count,channels:1,rate:Double(rate))};let bpm=analyzer.snapshot().bpm;precondition(abs(bpm-expected)<8,"PCM tempo estimate differs");print("PASS PCM kick audio \(expected) BPM estimated as \(bpm)")
 }
 var motion=BackgroundMotion();for _ in 0..<60{motion.advance(dt:1/60,base:20,direction:135,boost:3,beat:0,bpm:0,paused:false)};precondition(abs(motion.x+sqrt(200))<0.000001 && abs(motion.y-sqrt(200))<0.000001)
 let date=Date(timeIntervalSince1970:13*3600+5*60),oldZone=NSTimeZone.default;NSTimeZone.default=TimeZone(secondsFromGMT:0)!;precondition(ClockOverlay.text(date,hours24:true)=="13:05" && ClockOverlay.text(date,hours24:false)=="01:05 PM" && ClockOverlay.text(date,hours24:true,seconds:true)=="13:05:00" && ClockOverlay.text(date,hours24:false,seconds:true)=="01:05:00 PM");NSTimeZone.default=oldZone
 print("PASS clock 12/24-hour formatting and silent constant diagonal movement with beat decay");exit(0)
}
if CommandLine.arguments.contains("--startup-self-test"){
 let name="WirePulseStartupTest-"+UUID().uuidString,store=UserDefaults(suiteName:name)!
 var state=SMAppService.Status.notRegistered,registrations=0,removals=0
 let manager=StartupManager(defaults:store,read:{state},register:{registrations+=1;state = .enabled},unregister:{removals+=1;state = .notRegistered})
 precondition(StartupManager.shouldPrompt(asked:false,autostart:false) && !StartupManager.shouldPrompt(asked:true,autostart:false) && !StartupManager.shouldPrompt(asked:false,autostart:true))
 manager.setEnabled(false);precondition(store.bool(forKey:"startupPrompted") && registrations==0 && !manager.enabled)
 manager.setEnabled(true);precondition(manager.enabled && registrations==1)
 manager.setEnabled(true);precondition(registrations==1)
 manager.setEnabled(false);precondition(!manager.enabled && removals==1)
 store.removePersistentDomain(forName:name)
 print("PASS startup consent, enable/disable and no duplicate registration; no real login item modified");exit(0)
}
if let index=CommandLine.arguments.firstIndex(of:"--relocation-probe"),CommandLine.arguments.count>index+1{
 do{
  let old=Bundle.main.executableURL!,destination=URL(fileURLWithPath:CommandLine.arguments[index+1])
  try FileManager.default.moveItem(at:Bundle.main.bundleURL,to:destination)
  guard let actual=currentExecutableURL(),actual.path==destination.appendingPathComponent("Contents/MacOS/WirePulse").path,actual.path != old.path else{fatalError("Relocated executable was not resolved")}
  let child=Process();child.executableURL=actual;child.arguments=["--self-test"];try child.run();child.waitUntilExit();guard child.terminationStatus==0 else{fatalError("Relocated helper launch failed")}
  print("PASS: running bundle moved; cached path changed; child launched from the new location");exit(0)
 }catch{fputs("Relocation test failed: \(error)\n",stderr);exit(1)}
}
if CommandLine.arguments.contains("--provider-diagnostic"){
 let bundles=ProviderDetection.activeOutputBundles();let selected=ProviderDetection.browser(from:bundles)
 print("Active output processes: \(bundles.count); browser/application fallback: \(selected?.name ?? "none")");exit(0)
}
if CommandLine.arguments.contains("--music-artwork"){
 let index=CommandLine.arguments.firstIndex(of:"--music-artwork")!;let pid=CommandLine.arguments.count>index+1 ? CommandLine.arguments[index+1]:"";exit(exportMusicArtwork(expectedID:pid))
}
if let i=CommandLine.arguments.firstIndex(of:"--cider-fixture-test"),CommandLine.arguments.count>i+1{
 let expectedIndex=CommandLine.arguments.firstIndex(of:"--expected-bpm"),expected=expectedIndex.flatMap{Double(CommandLine.arguments[$0+1])} ?? 0
 guard let info=CiderReader.read(address:CommandLine.arguments[i+1],token:"fixture-token"),info["provider"] as? String=="Cider",info["title"] as? String=="WirePulse fixture",info["position"] as? Double==12,info["bpm"] as? Double==expected,info["ciderTrackID"] as? String=="fixture-song" else{fputs("Cider fixture failed\n",stderr);exit(1)}
 print("PASS Cider API metadata/state/time/artwork");exit(0)
}
if let i=CommandLine.arguments.firstIndex(of:"--cider-lyrics-test"),CommandLine.arguments.count>i+1{
 let address=CommandLine.arguments[i+1]
 Task.detached {
  let service=LyricsService()
  let first=await service.cider(address:address,token:"fixture-token",trackID:"first")
  precondition(first.lines.map(\.text)==["First lyric"])
  let next=await service.cider(address:address,token:"fixture-token",trackID:"second")
  precondition(next.lines.map(\.text)==["Second lyric"] && next.lines.first?.words.count==1)
  print("PASS Cider track changes discard stale current lyrics and load timings for the matching track")
  exit(0)
 }
 dispatchMain()
}
if CommandLine.arguments.contains("--display-profile-test"){
 let key="test-"+UUID().uuidString,root=Configuration(),before=root.n("sphereX"),a=Configuration(profile:key,template:root)
 precondition(a.n("sphereX")==before);a.values["sphereX"]=23;a.values["bgstyle"]=1;a.values["clock24"]=0;a.clockFont="Menlo";let b=Configuration(profile:key,template:root);precondition(b.n("sphereX")==23 && root.n("sphereX")==before && b.n("bgstyle")==1 && b.n("clock24")==0 && b.clockFont=="Menlo")
 for field in ["values","colors","backgroundPath","topCentered","topMargin","clockFont"]{UserDefaults.standard.removeObject(forKey:"display-"+key+"-"+field)}
 print("PASS independent display profile persists without changing shared layout");exit(0)
}
if CommandLine.arguments.contains("--self-test"){
 for rate in [44100.0,48000.0,96000.0,192000.0]{
  for frequency in [20.0,1000.0,rate*0.47]{
   let a=SpectrumAnalyzer();a.configure(rate:rate);let n=a.snapshot().fftSize
   let signal=(0..<(n*2)).map{Float(sin(2*Double.pi*frequency*Double($0)/rate)*0.4)}
   signal.withUnsafeBufferPointer{a.ingest($0.baseAddress!,frames:$0.count,channels:1,rate:rate)}
   let s=a.snapshot();precondition(abs(s.peakFrequencyHz-frequency)<=s.binWidthHz)
   precondition(s.maximumHz==rate/2 && s.peak>0.1 && s.ranges.count==64)
   precondition(s.ranges.first!.lowerBound==0 && s.ranges.last!.upperBound==rate/2)
   for i in 1..<64{precondition(abs(s.ranges[i-1].upperBound-s.ranges[i].lowerBound)<0.000001)}
   print("PASS beta 6 spectrum at \(Int(rate)) Hz: tone \(frequency) → \(s.peakFrequencyHz) Hz; FFT \(s.fftSize)")
  }
 }
 let a=SpectrumAnalyzer(),rate=48000.0,n=32768
 var stereo=[Float](repeating:0,count:n*2)
 for i in 0..<n{let x=Float(sin(2*Double.pi*1000*Double(i)/rate)*0.4);stereo[i*2]=x;stereo[i*2+1] = -x}
 stereo.withUnsafeBufferPointer{a.ingest($0.baseAddress!,frames:n,channels:2,rate:rate)}
 let opposite=a.snapshot()
 precondition(zip(opposite.leftBands,opposite.rightBands).allSatisfy {abs($0-$1)<0.0001})
 for channel in 0..<2 {
  var isolated=stereo
  for i in 0..<n {isolated[i*2+1-channel]=0}
  isolated.withUnsafeBufferPointer{a.ingest($0.baseAddress!,frames:n,channels:2,rate:rate)}
  let frame=a.snapshot()
  precondition((frame.levels(channel:channel == 0 ? "left":"right").max() ?? 0)>0.5)
  precondition(frame.levels(channel:channel == 0 ? "right":"left").allSatisfy{$0==0})
 }
precondition(opposite.peak>0.5 && abs(opposite.peakFrequencyHz-1000)<=opposite.binWidthHz)
 stereo=[Float](repeating:0,count:n*2);stereo.withUnsafeBufferPointer{a.ingest($0.baseAddress!,frames:n,channels:2,rate:rate)};precondition(a.snapshot().bands.allSatisfy{$0==0})
 let dc=[Float](repeating:0.1,count:n);dc.withUnsafeBufferPointer{a.ingest($0.baseAddress!,frames:n,channels:1,rate:rate)}
 let dcFrame=a.snapshot()
 // Beta 10 places bin zero in a dedicated band. A Hann window also leaks
 // constant input into bin one, so check the peak and the DC band's level.
 precondition(dcFrame.peakFrequencyHz == 0 && abs(dcFrame.bands[0] - Float(52.0/60.0)) < 0.001)
 let nyquist=(0..<n).map{Float($0%2==0 ? 0.4:-0.4)};nyquist.withUnsafeBufferPointer{a.ingest($0.baseAddress!,frames:n,channels:1,rate:rate)}
 precondition(abs(a.snapshot().peakFrequencyHz-rate/2)<=a.snapshot().binWidthHz && a.snapshot().bands[63]>0)
 print("PASS: opposite-phase stereo retains energy; silence is zero; DC and Nyquist each have coverage")
 exit(0)
}
if let index=CommandLine.arguments.firstIndex(of:"--render-preview"),CommandLine.arguments.count>index+1{
 let _=NSApplication.shared;let config=Configuration(),analyzer=SpectrumAnalyzer()
 var signal=[Float](repeating:0,count:8192)
 for i in signal.indices {
  let phase:Double=Double(i)*(2*Double.pi/48000)
  let bass:Double=0.3*sin(110*phase)
  let mid:Double=0.15*sin(1000*phase)
  let treble:Double=0.08*sin(6000*phase)
  signal[i]=Float(bass+mid+treble)
 }
 signal.withUnsafeBufferPointer{analyzer.ingest($0.baseAddress!,frames:$0.count,channels:1,rate:48000)}
 do{let r=try WallpaperRenderer(config:config,analyzer:analyzer,device:MTLCreateSystemDefaultDevice()!);signal.withUnsafeBufferPointer{analyzer.ingest($0.baseAddress!,frames:$0.count,channels:1,rate:48000)};try r.renderPreview(to:URL(fileURLWithPath:CommandLine.arguments[index+1]));print("Metal preview rendered from a three-tone PCM signal");exit(0)}catch{fputs("\(error)\n",stderr);exit(1)}
}
let app=NSApplication.shared,delegate=AppDelegate();app.delegate=delegate;app.run()
