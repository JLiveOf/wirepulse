import AppKit
import SwiftUI
import MetalKit
import Combine
import AVFoundation

final class WallpaperSurface {
 let config:Configuration;let window:NSWindow;let view:MTKView;let renderer:WallpaperRenderer;let background:BackgroundMedia;let screen:NSScreen
 var suspensionReason="";private var suspended=false
 private var imagePath=""
 private(set) var sceneRoot:SceneRoot?
 private var scenePreview:Configuration?
 private var desktopSplash:DesktopSplashView?
 private var splashLegacyScene:SceneRoot?
 private let backgroundDim=CALayer(),backgroundGradient=CAGradientLayer()
 private let audio:SystemAudio,media:NowPlaying
 private var legacy=[NSView]()
 init(screen:NSScreen,config:Configuration,audio:SystemAudio,media:NowPlaying)throws{
  self.config=config;self.audio=audio;self.media=media;self.screen=screen
  guard let device=MTLCreateSystemDefaultDevice() else{throw NSError(domain:"WirePulse",code:3,userInfo:[NSLocalizedDescriptionKey:"Este Mac no dispone de Metal"])}
  renderer=try WallpaperRenderer(config:config,analyzer:audio.analyzer,device:device,media:media)
  // This initializer takes screen-local coordinates; setFrame uses desktop coordinates.
  // Passing screen.frame here adds the secondary display origin twice (e.g. Sidecar).
  window=NSWindow(contentRect:NSRect(origin:.zero,size:screen.frame.size),styleMask:.borderless,backing:.buffered,defer:false,screen:screen)
  window.setFrame(screen.frame,display:false)
  window.title=L10n.text("WirePulse · fondo animado");window.level=NSWindow.Level(rawValue:Int(CGWindowLevelForKey(.desktopWindow))+1);window.collectionBehavior=[.canJoinAllSpaces,.stationary,.ignoresCycle];window.ignoresMouseEvents=true;window.hasShadow=false;window.isOpaque=true;window.isReleasedWhenClosed=false;window.hidesOnDeactivate=false
  let root=NSView(frame:NSRect(origin:.zero,size:screen.frame.size));root.wantsLayer=true;window.contentView=root;root.layer?.addSublayer(backgroundGradient)
  background=BackgroundMedia(frame:root.bounds);background.wantsLayer=true;background.layer?.contentsGravity = .resizeAspectFill;background.layer?.masksToBounds=true;background.autoresizingMask=[.width,.height];root.addSubview(background);backgroundDim.backgroundColor=NSColor.black.cgColor;background.layer?.addSublayer(backgroundDim)
  view=MTKView(frame:root.bounds,device:device);view.colorPixelFormat = .bgra8Unorm;view.autoResizeDrawable=false;view.framebufferOnly=true;view.layer?.isOpaque=false;view.autoresizingMask=[.width,.height];view.delegate=renderer;view.preferredFramesPerSecond=Int(config.n("fps"));root.addSubview(view)
  let overlay=NSHostingView(rootView:MusicCard(config:config,media:media,audio:audio));overlay.frame=root.bounds;overlay.autoresizingMask=[.width,.height];root.addSubview(overlay)
  let clock=NSHostingView(rootView:ClockOverlay(config:config));clock.frame=root.bounds;clock.autoresizingMask=[.width,.height];root.addSubview(clock)
  legacy=[view,overlay,clock]
  update(config:config);window.orderFrontRegardless()
 }
 private var lent=false
 func lend(_ draft:Configuration)->SceneRoot? {
  guard !lent, let scene=sceneRoot, draft.scene != nil else{return nil}
  lent=true
  sceneRoot=nil
  scene.removeFromSuperview()
  scene.lender=self
  scene.bind(draft,paused:false)
  return scene
 }
 func restore(_ scene:SceneRoot) {
  lent=false
  scene.removeFromSuperview()
  if let root=window.contentView,config.scene != nil {
   sceneRoot=scene
   scene.frame=root.bounds
   root.addSubview(scene)
   scene.bind(config,paused:suspended)
  }
  update(config:config)
 }
 func setScenePreview(_ draft:Configuration?) {
  guard scenePreview !== draft else{return}
  scenePreview=draft
  update(config:config)
 }
 func update(config original:Configuration){
  guard !lent else{return}
  let config=scenePreview ?? original
  if let sceneRoot,sceneRoot.config !== config {sceneRoot.removeFromSuperview();self.sceneRoot=nil}

  backgroundDim.frame=background.bounds;backgroundDim.opacity=config.scene != nil && !config.backgroundPath.isEmpty ? Float(config.n("dim")/100):0

  for child in legacy{child.isHidden=config.scene != nil || desktopSplash != nil};view.isPaused=config.scene != nil || desktopSplash != nil
  if config.scene != nil{if sceneRoot==nil,let root=window.contentView{let scene=SceneRoot(frame:root.bounds,config:config,audio:audio,media:media);scene.autoresizingMask=[.width,.height];root.addSubview(scene);sceneRoot=scene};sceneRoot?.refresh()}else{sceneRoot?.removeFromSuperview();sceneRoot=nil}
background.layer?.backgroundColor=config.gradient("backgroundcolor").enabled ? NSColor.clear.cgColor:config.color("backgroundcolor").cgColor
  let gradient=config.gradient("backgroundcolor");backgroundGradient.frame=background.bounds;backgroundGradient.isHidden = !gradient.enabled;let w=max(1,background.bounds.width),h=max(1,background.bounds.height);let(a,b)=gradient.points(w,h);backgroundGradient.startPoint=CGPoint(x:a.x/w,y:1-a.y/h);backgroundGradient.endPoint=CGPoint(x:b.x/w,y:1-b.y/h);let stops=gradient.palette(config.color("backgroundcolor").hex);backgroundGradient.colors=stops.map{NSColor(hex:$0.color).cgColor};backgroundGradient.locations=stops.map{NSNumber(value:$0.offset)}
  if imagePath != config.backgroundPath{imagePath=config.backgroundPath;background.load(imagePath)}
  suspend(suspended)
 }
 func showSplash(start:Double,caption:String?=nil) {
  guard desktopSplash == nil, let root=window.contentView else {return}
  let splash=DesktopSplashView(frame:root.bounds,start:start,caption:caption) { [weak self] in
   guard let self=self else {return}
   self.desktopSplash?.removeFromSuperview();self.desktopSplash=nil
   self.splashLegacyScene?.removeFromSuperview();self.splashLegacyScene=nil
   self.sceneRoot?.splashArea=nil
   self.update(config:self.config)
  }
  desktopSplash=splash
  let area=splash.centerArea
  if let sceneRoot {sceneRoot.splashArea=area}
  else {
   let draft=config.preview()
   var scene=SceneDocument.migrate(draft,root.bounds.size)
   scene.items.removeAll{$0.mediaBackground}
   draft.scene=scene
   let temporary=SceneRoot(frame:root.bounds,config:draft,audio:audio,media:media)
   temporary.splashArea=area
   root.addSubview(temporary)
   splashLegacyScene=temporary
  }
  root.addSubview(splash)
  update(config:config)
 }
 func suspend(_ paused:Bool){suspended=paused;view.isPaused=paused || config.paused || sceneRoot != nil || desktopSplash != nil;splashLegacyScene?.pause(paused);sceneRoot?.pause(paused);background.suspend(paused || config.paused)}
 var frameCount:UInt64{sceneRoot?.frameCount ?? renderer.frameCount}
 var statisticsObjects:[String:Int]{
  let items=config.scene?.items ?? []
  let images=items.filter{$0.kind=="image"}
  let gifs=images.filter{URL(fileURLWithPath:$0.asset).pathExtension.lowercased()=="gif"}.count
  let videoExtensions:Set<String>=["mp4","m4v","mov","webm","mkv","avi","wmv"]
  return ["total":items.count,"visible":items.filter{$0.visible && $0.opacity>0}.count,
          "stillImages":images.count-gifs,"gifs":gifs,
          "videos":items.filter{$0.mediaBackground && videoExtensions.contains(URL(fileURLWithPath:$0.asset).pathExtension.lowercased())}.count,
          "widgets":items.filter{$0.kind=="widget"}.count]
 }
 var statisticsTarget:Int {
  let requested=config.on("unlimitedfps") ? screen.maximumFramesPerSecond : min(screen.maximumFramesPerSecond,Int(config.n("fps")))
  return config.renderProfile=="Ligero" ? min(60,requested) : requested
 }
 var measuresDrawing:Bool{sceneRoot?.measuresDrawing ?? !view.isPaused}
 var fps:Double{suspended ? 0:(sceneRoot?.fps ?? renderer.fps)}
 func close(){suspend(true);window.orderOut(nil);window.close()}
}
final class AppDelegate:NSObject,NSApplicationDelegate{
 let config=Configuration(installDefaultScene:true),audio=SystemAudio(),media=NowPlaying(),startup=StartupManager()
 private var welcome:WelcomeController?
 private var editorWindow:SceneEditorWindow?
 func captureRoot(_ target:Configuration)->SceneRoot?{surfaces.first(where:{$0.config === target})?.sceneRoot}
 func desktopWindow(_ target:Configuration)->NSWindow?{
  surfaces.first(where:{$0.config === target})?.window
 }
 private var surfaces=[WallpaperSurface](),item:NSStatusItem!,settingsWindow:NSWindow?,timer:Timer?,subscriptions=Set<AnyCancellable>(),observers=[NSObjectProtocol](),resumeAudio=false,displayProfiles=[String:Configuration](),lastIndependent=false,sessionSuspended=false
 private var coverageTimer:Timer?
 private struct DisplayGeometry: Equatable {
  let id: String
  let frame: CGRect
  let scale: CGFloat
 }
 private var displayGeometry: [DisplayGeometry] = []
 private func currentDisplayGeometry() -> [DisplayGeometry] {
  NSScreen.screens.map { DisplayGeometry(id:displayKey($0),frame:$0.frame,scale:$0.backingScaleFactor) }
 }
 private func screenParametersChanged() {
  // A Dock change can alter the work area without altering the wallpaper bounds.
  guard currentDisplayGeometry() != displayGeometry else { return }
  rebuild()
  updateSuspensions()
 }
 private var sliderWheelMonitor:Any?
 private var finderEditObserver:NSObjectProtocol?
 private var splashStarted:Double?
 private var splashSound:AVAudioPlayer?
 private var safeMode = false
 private var ownsRecoverySession = false
 private func recoveryChoice(for session: RecoverySession.Record) -> RecoveryChoice {
  var choice = RecoveryChoice.close
  let panel = NSPanel(contentRect: .zero, styleMask: [.titled], backing: .buffered, defer: false)
  panel.title = "WirePulse"
  let content = NSHostingView(rootView: RecoveryView(session: session) {
   choice = $0
   NSApp.stopModal()
  })
  panel.contentView = content
  panel.setContentSize(content.fittingSize)
  panel.center()
  panel.makeKeyAndOrderFront(nil)
  NSApp.activate(ignoringOtherApps: true)
  NSApp.runModal(for: panel)
  panel.orderOut(nil)
  return choice
 }
 func applicationDidFinishLaunching(_ notification:Notification){
  media.onTempo={ [weak self] id,bpm,until,playing in self?.audio.playback(id,bpm,until,playing) }
  let normalLaunch = CommandLine.arguments.dropFirst().allSatisfy { ["--autostart", "--no-settings", "--edit-desktop"].contains($0) }
  if normalLaunch {
   if let previous = RecoverySession.interrupted() {
    switch recoveryChoice(for: previous) {
    case .close:
     RecoverySession.end()
     NSApp.terminate(nil)
     return
    case .safeMode: safeMode = true
    case .restart: break
    }
   }
   RecoverySession.begin()
   ownsRecoverySession = true
  }
  observers.append(NotificationCenter.default.addObserver(forName:Notification.Name("WirePulse.reportBug"),object:nil,queue:.main){[weak self] _ in
   self?.openBugReport()
  })
  observers.append(NotificationCenter.default.addObserver(forName:Notification.Name("WirePulse.resetSettings"),object:nil,queue:.main){[weak self] notification in
   self?.resetSettings(page:notification.object as? String,all:notification.userInfo?["all"] as? Bool == true,
                       complete:notification.userInfo?["complete"] as? Bool == true)
  })
  if safeMode {
   for screen in NSScreen.screens { _ = profileFor(screen) }
   NSApp.setActivationPolicy(.regular)
   showSettings()
   return
  }
  finderEditObserver=DistributedNotificationCenter.default().addObserver(forName:Notification.Name("dev.wirepulse.macos.editDesktop"),object:"WirePulse",queue:.main){[weak self] _ in self?.editDesktop()}
  sliderWheelMonitor=NSEvent.addLocalMonitorForEvents(matching:.scrollWheel){event in
   guard let window=event.window,let content=window.contentView else{return event}
   var target:NSView?=content.hitTest(content.convert(event.locationInWindow,from:nil))
   while let view=target {
    if view is NSSlider {
     var ancestor=view.superview
     while let parent=ancestor {
      if let scroll=parent as? NSScrollView {scroll.scrollWheel(with:event);break}
      ancestor=parent.superview
     }
     return nil
    }
    target=view.superview
   }
   return event
  }
  audio.preferredMusicProvider = {[weak self] in self?.media.provider ?? ""}
  if !WelcomeController.needsSetup() && !WelcomeController.needsNews(UpdateManager.newsIdentity){DispatchQueue.main.asyncAfter(deadline:.now()+5){Task{await UpdateManager.shared.check()}}}
  NSApp.setActivationPolicy(.accessory)
  item=NSStatusBar.system.statusItem(withLength:NSStatusItem.squareLength);item.button?.image=NSImage(systemSymbolName:"waveform.circle.fill",accessibilityDescription:"WirePulse")
  let menu=NSMenu();menu.addItem(withTitle:L10n.text("WirePulse · Ajustes…"),action:#selector(showSettings),keyEquivalent:",");menu.addItem(withTitle:L10n.text("Editar escritorio…"),action:#selector(editDesktop),keyEquivalent:"e");menu.addItem(withTitle:L10n.text("Pausar / reanudar animación"),action:#selector(toggleAnimation),keyEquivalent:"");menu.addItem(withTitle:L10n.text("Reiniciar audio del sistema"),action:#selector(restartAudio),keyEquivalent:"");menu.addItem(.separator());menu.addItem(withTitle:L10n.text("Salir de WirePulse"),action:#selector(quit),keyEquivalent:"q");for entry in menu.items{entry.target=self};item.menu=menu
  let menuBar=NSMenu(),appMenuItem=NSMenuItem();menuBar.addItem(appMenuItem);appMenuItem.submenu=menu.copy() as? NSMenu;NSApp.mainMenu=menuBar
  observers.append(NotificationCenter.default.addObserver(forName:Notification.Name("WirePulse.showNews"),object:nil,queue:.main){[weak self] _ in guard let self=self else{return};if let welcome=self.welcome{welcome.window.makeKeyAndOrderFront(nil);return};self.welcome=WelcomeController(audio:self.audio,startup:self.startup,initialSetup:false,playSound:true,showNews:true,directNews:true,onFinish:{[weak self] in self?.welcome=nil});self.welcome?.showNewsPage()})
  lastIndependent=config.independentDisplays;rebuild()
  if CommandLine.arguments.contains("--syphon-test"), SyphonOutput.available {
   DispatchQueue.main.asyncAfter(deadline:.now()+2) {
    NSLog("WirePulse Syphon test starting, displays: %d", SyphonOutput.shared.displays.count)
    SyphonOutput.shared.setEnabled(true)
   }
  }
  config.objectWillChange.sink{[weak self] _ in DispatchQueue.main.async{guard let self=self else{return};if self.lastIndependent != self.config.independentDisplays{self.lastIndependent=self.config.independentDisplays;if self.lastIndependent{for p in self.displayProfiles.values{if !p.hasSaved{p.copyLayout(from:self.config)}}};self.rebuild()}else{for surface in self.surfaces{surface.update(config:surface.config)}}}}.store(in:&subscriptions)
  observers.append(NotificationCenter.default.addObserver(forName:NSApplication.didChangeScreenParametersNotification,object:nil,queue:.main){[weak self] _ in self?.screenParametersChanged()})
  for name in [NSWorkspace.screensDidSleepNotification,NSWorkspace.sessionDidResignActiveNotification]{observers.append(NSWorkspace.shared.notificationCenter.addObserver(forName:name,object:nil,queue:.main){[weak self] _ in guard let self=self else{return};self.resumeAudio=self.resumeAudio||self.audio.requested;self.audio.stop();self.sessionSuspended=true;self.updateSuspensions()})}
  for name in [NSWorkspace.screensDidWakeNotification,NSWorkspace.sessionDidBecomeActiveNotification]{observers.append(NSWorkspace.shared.notificationCenter.addObserver(forName:name,object:nil,queue:.main){[weak self] _ in guard let self=self else{return};self.sessionSuspended=false;self.updateSuspensions();if self.resumeAudio{self.resumeAudio=false;self.audio.start()}})}
  coverageTimer=Timer.scheduledTimer(withTimeInterval:1,repeats:true){[weak self] _ in self?.updateSuspensions()}
  timer=Timer.scheduledTimer(withTimeInterval:2,repeats:true){[weak self] _ in guard let self=self else{return};Task{@MainActor in UpdateManager.shared.offerPending()};if self.welcome==nil{self.media.poll(source:self.config.mediaSource,ciderURL:self.config.ciderURL,ciderToken:self.config.ciderToken)};self.writeStatus()}
  let diagnostic=CommandLine.arguments.dropFirst().contains{$0.hasPrefix("--") && $0 != "--autostart" && $0 != "--no-settings"}
  let initialSetup=WelcomeController.needsSetup()
  let needsNews=WelcomeController.needsNews(UpdateManager.newsIdentity)
  let presentWelcome = { [weak self] in
   guard let self else{return}
   let version=Bundle.main.object(forInfoDictionaryKey:"CFBundleShortVersionString") as? String ?? ""
   if version.hasPrefix("6.0.0-exp.") || version.contains("-beta.") {
    let notice=NSAlert()
    notice.alertStyle = .warning
    notice.messageText="WirePulse · Beta"
    notice.informativeText=L10n.text("Esto es una versión beta de WirePulse. Carece de las optimizaciones y el control de calidad de las versiones estables, por lo que ve con pies de plomo y reporta a GitHub cada error que encuentres. De verdad, sería una ayuda genial.")
    NSApp.activate(ignoringOtherApps:true)
    notice.runModal()
   }
   guard initialSetup || needsNews else{return}
   self.welcome=WelcomeController(audio:self.audio,startup:self.startup,config:self.config,initialSetup:initialSetup,showNews:needsNews,skipIntro:true,onLayoutChoice:initialSetup ? {[weak self] clean,tour in
    guard let self else{return}
    if tour{self.openEditor(self.config,tutorial:true,clean:clean)}
    else if let layout=SceneDocument.startingLayout(clean:clean){self.config.scene=layout;self.config.backgroundPath=""}
   }:nil,onFinish:{[weak self] in let finished=self?.welcome?.finished==true;self?.welcome=nil;if self?.audio.requested==false{self?.audio.start()};if finished{Task{await UpdateManager.shared.check()}}})
  }
  if !diagnostic && !surfaces.isEmpty && (initialSetup || WelcomeController.showOnStartup) {
   let start=ProcessInfo.processInfo.systemUptime
   splashStarted=start
   playSplashSound()
   surfaces.forEach{$0.showSplash(start:start)}
   DispatchQueue.main.asyncAfter(deadline:.now()+6.2){[weak self] in
    self?.splashStarted=nil;self?.splashSound=nil
    presentWelcome()
   }
  } else if !diagnostic {presentWelcome()}
  if !initialSetup || diagnostic{DispatchQueue.main.asyncAfter(deadline:.now()+0.8){[weak self] in self?.audio.start()}}
  if CommandLine.arguments.contains("--edit-desktop") { DispatchQueue.main.asyncAfter(deadline:.now()+0.3){[weak self] in self?.editDesktop()} }

 }
 private func playSplashSound(){
  guard let url=Bundle.main.url(forResource:"Welcome",withExtension:"wav") else{return}
  splashSound=try? AVAudioPlayer(contentsOf:url)
  splashSound?.play()
 }
 private func rebuild(){displayGeometry=currentDisplayGeometry();if let window=settingsWindow{window.contentView=nil};for s in surfaces{s.close()};surfaces=[];do{for screen in NSScreen.screens{let profile=profileFor(screen);surfaces.append(try WallpaperSurface(screen:screen,config:config.independentDisplays ? profile:config,audio:audio,media:media));if let start=splashStarted{surfaces.last?.showSplash(start:start)}};MainActor.assumeIsolated { refreshSyphonDisplays() };applyMirroredEditor()}catch{NSAlert(error:L10n.error(error)).runModal()};if let window=settingsWindow{window.contentView=NSHostingView(rootView:DisplaySettingsView(root:config,audio:audio,media:media,profiles:displayProfiles,startup:startup,safeMode:safeMode,edit:{[weak self] target in self?.openEditor(target)},tutorial:{[weak self] target in self?.showTutorialGuide(target)},editDisplay:{[weak self] target,display in self?.openEditor(target,display:display)}))}}
 private func profileFor(_ screen:NSScreen)->Configuration{let key=displayKey(screen);if let p=displayProfiles[key]{return p};let p=Configuration(profile:key,template:config);displayProfiles[key]=p;p.objectWillChange.sink{[weak self] _ in DispatchQueue.main.async{guard let self=self else{return};for surface in self.surfaces{surface.update(config:surface.config)}}}.store(in:&subscriptions);return p}
 func applicationShouldHandleReopen(_ sender:NSApplication,hasVisibleWindows flag:Bool)->Bool{showSettings();return true}
 @objc func showSettings(){
  if let welcome=welcome{NSApp.activate(ignoringOtherApps:true);welcome.window.makeKeyAndOrderFront(nil);return}
  if settingsWindow==nil{let window=NSWindow(contentRect:NSRect(x:0,y:0,width:820,height:680),styleMask:[.titled,.closable,.miniaturizable,.resizable],backing:.buffered,defer:false);window.title=safeMode ? L10n.text("WirePulse · Modo seguro"):L10n.text("WirePulse · Hibiki Prototype 014 · Ajustes");window.contentView=NSHostingView(rootView:DisplaySettingsView(root:config,audio:audio,media:media,profiles:displayProfiles,startup:startup,safeMode:safeMode,edit:{[weak self] target in self?.openEditor(target)},tutorial:{[weak self] target in self?.showTutorialGuide(target)},editDisplay:{[weak self] target,display in self?.openEditor(target,display:display)}));window.center();window.isReleasedWhenClosed=false;settingsWindow=window}
  NSApp.activate(ignoringOtherApps:true);settingsWindow?.makeKeyAndOrderFront(nil)
 }
 private func showTutorialGuide(_ target:Configuration){
  guard !safeMode else{return}
  if let welcome{welcome.window.makeKeyAndOrderFront(nil);return}
  welcome=WelcomeController(audio:audio,startup:startup,initialSetup:false,startWithLayout:true,onLayoutChoice:{[weak self] clean,tour in
   if tour{self?.openEditor(target,tutorial:true,clean:clean)}
  },onFinish:{[weak self] in self?.welcome=nil})
 }
 @objc func editDesktop(){openEditor(config.independentDisplays ? profileFor(NSScreen.main ?? NSScreen.screens[0]):config)}
 func openEditor(_ target:Configuration,tutorial:Bool=false,clean:Bool=false,display:String?=nil){guard !safeMode else{return};if welcome != nil{showSettings();return};if let editor=editorWindow,editor.isVisible{editor.makeKeyAndOrderFront(nil);return};let screen=NSScreen.screens.first{displayKey($0)==display} ?? NSScreen.screens.first{config.independentDisplays && displayProfiles[displayKey($0)] === target} ?? NSScreen.main ?? NSScreen.screens[0];surfaces.first(where:{displayKey($0.screen)==displayKey(screen)})?.suspend(true);let editor=SceneEditorWindow(screen:screen,config:target,mediaConfiguration:config,audio:audio,media:media,tutorial:tutorial,clean:clean);editorWindow=editor
  if !tutorial,let window=desktopWindow(target){editor.model.originalThumbnail=TimePulse.thumbnail(window)}
  if !tutorial && !clean {
   editor.liveScene = { [weak self] screen,draft in
    self?.surfaces.first(where:{displayKey($0.screen)==displayKey(screen)})?.lend(draft)
   }
  }
  if config.independentDisplays && !tutorial{
  for available in NSScreen.screens where available != screen {
   let key=displayKey(available)
   editor.model.setTransferTarget(key,screen:available,profile:profileFor(available))
  }
 };applyMirroredEditor();updateSuspensions();editor.onFinish={[weak self] in self?.editorWindow=nil;self?.applyMirroredEditor();self?.updateSuspensions()};editor.onTutorialCompleted={[weak self] in
  guard let self,let surface=self.surfaces.first(where:{displayKey($0.screen)==displayKey(screen)}) else{return}
  self.playSplashSound()
  let player=self.splashSound
  surface.showSplash(start:ProcessInfo.processInfo.systemUptime,caption:L10n.text("Buen trabajo, disfruta de WirePulse"))
  DispatchQueue.main.asyncAfter(deadline:.now()+6.2){[weak self] in if self?.splashSound === player{self?.splashSound=nil}}
 };NSApp.activate(ignoringOtherApps:true);editor.makeKeyAndOrderFront(nil);editor.enterEditingPresentation()}
 private func applyMirroredEditor() {
  guard let editor=editorWindow else{return}
  let edited=editor.screen.map(displayKey)
  let secondary=editor.model.tutorialSession ? [] : NSScreen.screens.filter{screen in
   let key=displayKey(screen)
   return key != edited && (!config.independentDisplays || editor.model.transferPreview(key) != nil)
  }
  editor.updateSecondaryCanvases(secondary,audio:audio,media:media)
 }
 @MainActor private func refreshSyphonDisplays() {
  guard SyphonOutput.available else { return }
  SyphonOutput.shared.setDisplays(surfaces.map {
   let scale = $0.screen.backingScaleFactor
   return SyphonOutput.Display(id:displayKey($0.screen), title:$0.screen.localizedName,
                               window:CGWindowID($0.window.windowNumber),
                               size:CGSize(width:$0.screen.frame.width * scale, height:$0.screen.frame.height * scale))
  })
 }
 private func updateSuspensions(){
  let syphonWindow = MainActor.assumeIsolated {
   SyphonOutput.shared.setSuspended(sessionSuspended || editorWindow != nil || welcome != nil || splashStarted != nil)
   return SyphonOutput.shared.activeWindow
  }
let windows=(CGWindowListCopyWindowInfo([.optionOnScreenOnly,.excludeDesktopElements],kCGNullWindowID) as? [[String:Any]]) ?? [];for surface in surfaces{let editing=editorWindow.map{(!$0.model.tutorialSession && (!config.independentDisplays || $0.model.transferPreview(displayKey(surface.screen)) != nil)) || $0.screen.map(displayKey)==displayKey(surface.screen)} ?? false;surface.suspensionReason=sessionSuspended ? "sesión suspendida":editing ? "editor de escritorio":syphonWindow == CGWindowID(surface.window.windowNumber) ? "":DisplayPolicy.reason(screen:surface.screen,config:surface.config,windows:windows);surface.suspend(!surface.suspensionReason.isEmpty)}}
 @objc func toggleAnimation(){config.paused.toggle();for profile in displayProfiles.values{profile.paused=config.paused}}
 @objc func restartAudio(){audio.start()}
 private func resetSettings(page:String?,all:Bool,complete:Bool) {
  do {
   guard editorWindow == nil, !config.layoutTransferRunning,
         !displayProfiles.values.contains(where:{$0.layoutTransferRunning}) else {
    throw NSError(domain:"WirePulse",code:1,userInfo:[NSLocalizedDescriptionKey:L10n.text("Guarda o cancela el editor antes de restablecer WirePulse.")])
   }
   if complete {
    startup.setEnabled(false)
    guard !startup.enabled else {
     throw NSError(domain:"WirePulse",code:2,userInfo:[NSLocalizedDescriptionKey:startup.note])
    }
    guard let domain=Bundle.main.bundleIdentifier else {return}
    let fm=FileManager.default
    let data=fm.urls(for:.applicationSupportDirectory,in:.userDomainMask)[0].appendingPathComponent("WirePulse",isDirectory:true)
    if fm.fileExists(atPath:data.path) {try fm.removeItem(at:data)}
    CiderReader.saveToken("")
    UserDefaults.standard.removePersistentDomain(forName:domain)
    let relaunch=Process()
    relaunch.executableURL=URL(fileURLWithPath:"/bin/sh")
    relaunch.arguments=["-c","while kill -0 \"$1\" 2>/dev/null; do sleep 0.1; done; exec /usr/bin/open \"$2\"",
                        "wirepulse-relaunch",String(ProcessInfo.processInfo.processIdentifier),Bundle.main.bundleURL.path]
    try relaunch.run()
    NSApp.terminate(nil)
    return
   }
   let pages=all ? ["Audio","Conexiones de terceros","Rendimiento","Inicio"] : [page ?? ""]
   for category in pages {
    switch category {
    case "Audio":
     audio.focusMusic=false
     media.useCiderBpm=false;audio.tempoPulses=false;audio.bassPulses=false
     audio.estimateBpm=true
    case "Conexiones de terceros":
     config.ciderURL="http://127.0.0.1:10767"
     config.ciderToken=""
     UserDefaults.standard.removeObject(forKey:"lrclibAppID")
    case "Rendimiento":
     for profile in [config]+Array(displayProfiles.values) {
      profile.renderProfile="Automático"
      profile.paused=false
      for control in controls where control.group=="Rendimiento" {
       profile.values[control.id]=Configuration.defaults[control.id]
      }
     }
    case "Inicio":
     startup.setEnabled(false)
     WelcomeController.showOnStartup=false
     UpdateManager.shared.configure(channel:"stable",automatic:true,skipped:"")
     L10n.setPreference("system")
    default:break
    }
   }
  } catch {
   NSAlert(error:L10n.error(error)).runModal()
  }
 }
 @objc func quit(){NSApp.terminate(nil)}
 func applicationShouldTerminateAfterLastWindowClosed(_ sender:NSApplication)->Bool{safeMode}
 func applicationWillTerminate(_ notification:Notification){SyphonOutput.shared.setEnabled(false);if ownsRecoverySession{RecoverySession.end()};if let finderEditObserver{DistributedNotificationCenter.default().removeObserver(finderEditObserver)};if let sliderWheelMonitor{NSEvent.removeMonitor(sliderWheelMonitor)};audio.stop();for s in surfaces{s.close()};timer?.invalidate();coverageTimer?.invalidate();for observer in observers{NotificationCenter.default.removeObserver(observer);NSWorkspace.shared.notificationCenter.removeObserver(observer)}}
 private var sessionReport=[String]()
 private func captureReportSample() {
  let snapshot=audio.analyzer.snapshot()
  let providers=["Apple Music","Spotify","Cider","AirPlay","Safari","Firefox","Chrome","YouTube","YouTube Music"]
  let provider=providers.contains(media.provider) ? media.provider : "other"
  let fps=surfaces.first?.fps ?? 0
  let sample="[\(Date().ISO8601Format())] rate=\(Int(snapshot.sampleRate)) fft=\(snapshot.fftSize) focus=\(audio.focusMusic) provider=\(provider) playing=\(media.playing) displays=\(surfaces.count) fps=\(Int(fps))"
  if sessionReport.count>=10 {sessionReport.removeFirst()}
  sessionReport.append(sample)
  RecoverySession.append(sample)
 }
 private func openBugReport() {
  if let url=URL(string:"https://github.com/JLiveOf/wirepulse/issues/new"){NSWorkspace.shared.open(url)}
 }
 private func writeStatus(){captureReportSample();let snapshot=audio.analyzer.snapshot();let folder=FileManager.default.urls(for:.applicationSupportDirectory,in:.userDomainMask)[0].appendingPathComponent("WirePulse",isDirectory:true)
  let status:[String:Any]=["pid":ProcessInfo.processInfo.processIdentifier,"executablePath":currentExecutableURL()?.path ?? "unavailable","version":Bundle.main.object(forInfoDictionaryKey:"CFBundleShortVersionString") as? String ?? "development","nativeRenderer":"Metal","audioBackend":"Core Audio process tap","audioRunning":audio.running,"mediaSource":config.mediaSource,"detectedProvider":media.provider,"hasArtwork":media.artwork != nil,"artworkStatus":media.artworkState,"backgroundColor":config.colors["backgroundcolor"] ?? "","spectrumY":config.n("spectrumY"),"spectrumHeight":config.n("spectrumHeight"),"audioStatus":audio.status,"beat":snapshot.beat,"bpm":snapshot.bpm,"beatConfidence":snapshot.beatConfidence,"fftFrames":snapshot.frames,"sampleRate":snapshot.sampleRate,"fftSize":snapshot.fftSize,"binWidthHz":snapshot.binWidthHz,"maximumHz":snapshot.maximumHz,"peakFrequencyHz":snapshot.peakFrequencyHz,"lastAudioAge":snapshot.age,"peakBand":snapshot.peak,"screenCount":surfaces.count,"layerDrag":LayerTable.dragStatus,"renderedFrames":surfaces.map{$0.frameCount},"displays":surfaces.map{["name":$0.screen.localizedName,"refreshHz":$0.screen.maximumFramesPerSecond,"renderedFps":$0.fps,"paused":$0.config.paused,"measuresDrawing":$0.measuresDrawing,"targetFps":$0.statisticsTarget,"objects":$0.statisticsObjects,"suspensionReason":$0.suspensionReason] as [String:Any]},"timestamp":Date().timeIntervalSince1970]
  do{try FileManager.default.createDirectory(at:folder,withIntermediateDirectories:true);try JSONSerialization.data(withJSONObject:status,options:[.prettyPrinted,.sortedKeys]).write(to:folder.appendingPathComponent("status.json"),options:.atomic)}catch{}
 }
}
