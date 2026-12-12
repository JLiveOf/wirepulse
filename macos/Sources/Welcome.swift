import AppKit
import AVFoundation

final class WelcomeName:NSTextField {
 private let gradient=CAGradientLayer()
 var reveal:CGFloat=0{didSet{wantsLayer=true;alphaValue=reveal<=0 ? 0:1;guard reveal<1 else{layer?.mask=nil;return};let edge=reveal*1.4-0.2;CATransaction.begin();CATransaction.setDisableActions(true);gradient.frame=bounds;gradient.startPoint=CGPoint(x:0,y:0.5);gradient.endPoint=CGPoint(x:1,y:0.5);gradient.colors=[NSColor.white.cgColor,NSColor.white.cgColor,NSColor.clear.cgColor,NSColor.clear.cgColor];gradient.locations=[0,NSNumber(value:Double(max(0,min(1,edge-0.2)))),NSNumber(value:Double(max(0,min(1,edge+0.2)))),1];layer?.mask=gradient;CATransaction.commit()}}
}

final class WelcomeController:NSObject,NSWindowDelegate {
 static var active=false
 static let versionKey="welcomeCompletedVersion",splashKey="showSplashOnStartup",newsKey="seenNewsVersion",newsMusicMutedKey="newsMusicMuted",setupMusicMutedKey="setupMusicMuted"
 static func needs(_ version:String,defaults:UserDefaults = .standard)->Bool{defaults.string(forKey:versionKey) != version}
 static func needsSetup(defaults:UserDefaults = .standard)->Bool{(defaults.string(forKey:versionKey) ?? "").isEmpty && !defaults.bool(forKey:"startupPrompted") && !defaults.bool(forKey:"hasLaunched")}
 static func needsNews(_ version:String,defaults:UserDefaults = .standard)->Bool{defaults.string(forKey:newsKey) != version}
 static var showOnStartup:Bool{get{UserDefaults.standard.bool(forKey:splashKey)}set{UserDefaults.standard.set(newValue,forKey:splashKey)}}
 let window:NSWindow
 private let root=NSView(),logo=NSImageView(),name=WelcomeName(labelWithString:"WirePulse"),form=NSStackView()
 private let audio:SystemAudio,startup:StartupManager,onFinish:()->Void,initialSetup:Bool,showNews:Bool,audioEnabled:Bool
 private let config:Configuration?
 private let music=SetupMusic()
 private(set) var phase="intro"
 private(set) var newsAcknowledged=false
 var finished:Bool{completed}
 private var finishing=false
 private var expanded=false,musicButton:NSButton?
 private let acknowledgeNews:()->Void
 private let onLayoutChoice:((Bool,Bool)->Void)?
 private var layoutChoice:(clean:Bool,tour:Bool)?
 private var cleanLayout=false
 private var timer:Timer?,player:AVAudioPlayer?,permissionStatus:NSTextField?,setup=false,completed=false
 private var startToggle:NSButton?,updatesToggle:NSButton?,splashToggle:NSButton?,fullscreenToggle:NSButton?,maximizedToggle:NSButton?,channel:NSPopUpButton?,errorLabel:NSTextField?
 init(audio:SystemAudio,startup:StartupManager,config:Configuration?=nil,initialSetup:Bool=true,playSound:Bool=true,showNews:Bool=false,directNews:Bool=false,skipIntro:Bool=false,acknowledgeNews:@escaping()->Void={UserDefaults.standard.set(UpdateManager.newsIdentity,forKey:WelcomeController.newsKey)},startWithLayout:Bool=false,onLayoutChoice:((Bool,Bool)->Void)?=nil,onFinish:@escaping()->Void){
  self.audio=audio;self.startup=startup;self.config=config;self.initialSetup=initialSetup;self.onFinish=onFinish;self.showNews=showNews;self.audioEnabled=playSound;self.acknowledgeNews=acknowledgeNews;self.onLayoutChoice=onLayoutChoice
  window=NSWindow(contentRect:NSRect(x:0,y:0,width:620,height:640),styleMask:[.titled,.closable,.fullSizeContentView],backing:.buffered,defer:false)
  super.init();Self.active=true;window.appearance=NSAppearance(named:.darkAqua);window.title="WirePulse";window.titleVisibility = .hidden;window.titlebarAppearsTransparent=true;window.isOpaque=false;window.backgroundColor = .clear;window.isMovableByWindowBackground=true;window.isReleasedWhenClosed=false;window.delegate=self;window.level = .floating;window.collectionBehavior=[.canJoinAllSpaces,.fullScreenAuxiliary]
  window.standardWindowButton(.closeButton)?.isHidden=true;window.standardWindowButton(.miniaturizeButton)?.isHidden=true;window.standardWindowButton(.zoomButton)?.isHidden=true
  // Resolve the native class at runtime so older build SDKs and macOS 14/15 remain supported.
  let backdrop:NSView
  if #available(macOS 26.0,*),let type=NSClassFromString("NSGlassEffectView") as? NSView.Type{let glass=type.init(frame:NSRect(x:0,y:0,width:620,height:640));glass.setValue(root,forKey:"contentView");glass.setValue(0,forKey:"cornerRadius");glass.setValue(0,forKey:"style");glass.setValue(NSColor.black.withAlphaComponent(0.55),forKey:"tintColor");backdrop=glass}
  else{let blur=NSVisualEffectView(frame:NSRect(x:0,y:0,width:620,height:640));blur.material = .hudWindow;blur.blendingMode = .behindWindow;blur.state = .active;blur.addSubview(root);backdrop=blur}
  window.contentView=backdrop;root.frame=backdrop.bounds;root.autoresizingMask=[.width,.height];root.wantsLayer=true;root.layer?.backgroundColor=NSColor.black.withAlphaComponent(0.32).cgColor
  logo.image=NSImage(named:NSImage.applicationIconName);logo.imageScaling = .scaleProportionallyUpOrDown;logo.frame=NSRect(x:28,y:572,width:42,height:42);root.addSubview(logo);name.isBezeled=false;name.drawsBackground=false;name.isEditable=false;name.textColor = .white;name.font = .systemFont(ofSize:22,weight:.bold);name.frame=NSRect(x:84,y:567,width:190,height:42);name.reveal=1;root.addSubview(name)
  form.orientation = .vertical;form.alignment = .leading;form.spacing=10;form.frame=NSRect(x:36,y:28,width:548,height:500);root.addSubview(form)
  window.center()
  if !initialSetup && !showNews && !startWithLayout{window.close()}
  else{
   if startWithLayout{chooseLayout()}else if directNews{showNewsPage()}else{showSetup()}
   NSApp.activate(ignoringOtherApps:true);window.makeKeyAndOrderFront(nil)
  }
 }
 private func label(_ text:String,_ size:CGFloat=14)->NSTextField{let field=NSTextField(wrappingLabelWithString:L10n.text(text));field.font = .systemFont(ofSize:size);field.textColor = .white;field.preferredMaxLayoutWidth=548;return field}
 private func button(_ title:String,_ action:Selector)->NSButton{let b=NSButton(title:L10n.text(title),target:self,action:action);b.bezelStyle = .rounded;return b}
 private func clearForm(){for view in form.arrangedSubviews{form.removeArrangedSubview(view);view.removeFromSuperview()}}
 @objc private func requestAudio(){audio.start()}
 @objc private func openPermissions(){if let url=URL(string:"x-apple.systempreferences:com.apple.preference.security?Privacy_AudioCapture"){NSWorkspace.shared.open(url)}}
 private func refreshPermission(){permissionStatus?.stringValue=L10n.text(audio.running ? "Audio del sistema preparado.":audio.status)}
 func showSetup(){guard phase=="intro" else{return};if !initialSetup{if showNews{showNewsPage()}else{window.close()};return};setup=true;phase="setup";music.muted=UserDefaults.standard.bool(forKey:Self.setupMusicMutedKey);clearForm();form.spacing=10
  form.addArrangedSubview(label("Vamos a preparar tu escritorio",23))
  form.addArrangedSubview(label("Activa el permiso de audio para que el fondo reaccione a tu música. Puedes continuar sin activarlo."))
  let permissions=NSStackView(views:[button("Activar audio",#selector(requestAudio)),button("Abrir permisos del sistema",#selector(openPermissions))]);permissions.orientation = .horizontal;permissions.spacing=10;form.addArrangedSubview(permissions);let status=label(audio.status,12);permissionStatus=status;form.addArrangedSubview(status)
  startup.refresh();let start=NSButton(checkboxWithTitle:L10n.text("Abrir WirePulse al iniciar sesión"),target:nil,action:nil);start.state=startup.enabled ? .on:.off;startToggle=start;form.addArrangedSubview(start)
  let updates=NSButton(checkboxWithTitle:L10n.text("Comprobar actualizaciones automáticamente"),target:nil,action:nil);updates.state=UpdateManager.shared.preferences.automatic ? .on:.off;updatesToggle=updates;form.addArrangedSubview(updates)
  let splash=NSButton(checkboxWithTitle:L10n.text("Mostrar la splash en cada inicio"),target:nil,action:nil);splash.state=Self.showOnStartup ? .on:.off;splashToggle=splash;form.addArrangedSubview(splash)
  let fullscreen=NSButton(checkboxWithTitle:L10n.text("Pausar con una app a pantalla completa"),target:nil,action:nil)
  fullscreen.state=(config?.on("pausefullscreen") ?? true) ? .on:.off
  fullscreenToggle=fullscreen;form.addArrangedSubview(fullscreen)
  let maximized=NSButton(checkboxWithTitle:L10n.text("Pausar con una ventana maximizada"),target:nil,action:nil)
  maximized.state=(config?.on("pausemaximized") ?? true) ? .on:.off
  maximizedToggle=maximized;form.addArrangedSubview(maximized)
  form.addArrangedSubview(label("Canal de actualizaciones"));let picker=NSPopUpButton();picker.addItems(withTitles:[L10n.text("Estable"),L10n.text("Beta (prereleases)")]);picker.selectItem(at:UpdateManager.shared.preferences.channel=="beta" ? 1:0);channel=picker;form.addArrangedSubview(picker)
  form.addArrangedSubview(label("Puedes cambiar estas opciones más adelante en Ajustes."));let error=label("");error.textColor = .systemOrange;errorLabel=error;form.addArrangedSubview(error);let finish=button(showNews ? "Continuar":"Empezar",#selector(save));finish.keyEquivalent="\r";form.addArrangedSubview(footer(finish));expand()
 }
 @objc private func save(){let desired=startToggle?.state == .on;if desired != startup.enabled{startup.setEnabled(desired)};guard startup.enabled==desired else{errorLabel?.stringValue=L10n.text(startup.note);return};UpdateManager.shared.configure(channel:channel?.indexOfSelectedItem==1 ? "beta":"stable",automatic:updatesToggle?.state == .on);guard UpdateManager.shared.lastSaveSucceeded else{errorLabel?.stringValue=UpdateManager.shared.status;return};config?.values["pausefullscreen"]=fullscreenToggle?.state == .on ? 1:0;config?.values["pausemaximized"]=maximizedToggle?.state == .on ? 1:0;Self.showOnStartup=splashToggle?.state == .on;UserDefaults.standard.set(UpdateManager.installed,forKey:Self.versionKey);UserDefaults.standard.set(true,forKey:"hasLaunched");UserDefaults.standard.set(true,forKey:"startupPrompted");completed=true;if showNews{showNewsPage()}else if onLayoutChoice != nil{chooseLayout()}else{finishWithEffect()}}
 private var musicLabel:String {
  if phase=="news"{return music.muted ? "Activar canción de What's New":"Silenciar canción de What's New"}
  return music.muted ? "Activar canción de inicio":"Silenciar canción de inicio"
 }
 @objc private func toggleMusic(){
  music.muted.toggle()
  UserDefaults.standard.set(music.muted,forKey:phase=="news" ? Self.newsMusicMutedKey:Self.setupMusicMutedKey)
  musicButton?.title=L10n.text(musicLabel)
 }
 private func footer(_ finish:NSButton)->NSStackView{let mute=button(musicLabel,#selector(toggleMusic));musicButton=mute;let row=NSStackView(views:[mute,finish]);row.orientation = .horizontal;row.spacing=12;return row}
 private func expand(){
  if audioEnabled{music.start()}
  form.isHidden=false;form.alphaValue=1
  if expanded && !NSWorkspace.shared.accessibilityDisplayShouldReduceMotion {
   form.wantsLayer=true
   let slide=CABasicAnimation(keyPath:"transform.translation.y");slide.fromValue = -28;slide.toValue=0
   let fade=CABasicAnimation(keyPath:"opacity");fade.fromValue=0;fade.toValue=1
   let entrance=CAAnimationGroup();entrance.animations=[slide,fade];entrance.duration=0.25
   entrance.timingFunction=CAMediaTimingFunction(name:.easeOut)
   slide.duration=entrance.duration;fade.duration=entrance.duration
   form.layer?.add(entrance,forKey:"pageEntrance")
  }
  window.standardWindowButton(.closeButton)?.isHidden=false
  expanded=true;timer?.invalidate()
  if phase=="setup"{timer=Timer.scheduledTimer(withTimeInterval:0.5,repeats:true){[weak self] _ in self?.refreshPermission()}}
 }
 @objc private func toggleHistory(_ sender:NSButton) {
  guard let scroll=sender.enclosingScrollView,let rows=scroll.documentView as? NSStackView,
        let index=rows.arrangedSubviews.firstIndex(of:sender) else{return}
  let hidden=sender.tag==1
  sender.tag=hidden ? 0:1
  sender.title=(hidden ? "▸ ":"▾ ")+L10n.text("Cambios de versiones anteriores")
  let clip=scroll.contentView
  let top=rows.isFlipped ? clip.bounds.minY : rows.bounds.height-clip.bounds.maxY
  for view in rows.arrangedSubviews.dropFirst(index+1) {view.isHidden=hidden}
  rows.layoutSubtreeIfNeeded()
  rows.setFrameSize(NSSize(width:548,height:max(320,rows.fittingSize.height)))
  let limit=rows.bounds.height-clip.bounds.height
  clip.scroll(to:NSPoint(x:0,y:min(limit,max(0,rows.isFlipped ? top:limit-top))))
  scroll.reflectScrolledClipView(clip)
 }
 func showNewsPage(){guard phase != "news" else{return};phase="news";music.muted=UserDefaults.standard.bool(forKey:Self.newsMusicMutedKey);clearForm();permissionStatus=nil;form.spacing=18
  let title=label("Novedades de\nWirePulse",32);title.font = .systemFont(ofSize:32,weight:.bold);title.alignment = .center;title.widthAnchor.constraint(equalToConstant:548).isActive=true;form.addArrangedSubview(title)
  let version=label(UpdateManager.installed,13);version.textColor=NSColor(calibratedRed:1,green:0.65,blue:0.75,alpha:1);version.alignment = .center;version.widthAnchor.constraint(equalToConstant:548).isActive=true;form.addArrangedSubview(version)
  let rows=NSStackView();rows.orientation = .vertical;rows.alignment = .leading;rows.spacing=22
  rows.detachesHiddenViews=false
  var previous:String?
  let toggle=NSButton(title:"▸ "+L10n.text("Cambios de versiones anteriores"),target:self,action:#selector(toggleHistory(_:)))
  toggle.isBordered=false;toggle.alignment = .left
  for feature in WhatsNewContent.entries{
   if let version=feature.historyVersion,version != previous {
    if previous == nil {rows.addArrangedSubview(toggle)}
    previous=version
    let heading=label(version,13)
    heading.font = .systemFont(ofSize:13,weight:.semibold)
    rows.addArrangedSubview(heading)
   }
   let symbol=feature.icon=="music" ? "music.note":feature.icon=="update" ? "arrow.triangle.2.circlepath":"sparkles";let icon=NSImageView(image:NSImage(systemSymbolName:symbol,accessibilityDescription:L10n.text(feature.title)) ?? NSImage());icon.contentTintColor = .systemPink;icon.imageScaling = .scaleProportionallyUpOrDown;icon.widthAnchor.constraint(equalToConstant:32).isActive=true;icon.heightAnchor.constraint(equalToConstant:36).isActive=true
   let copy=NSStackView();copy.orientation = .vertical;copy.alignment = .leading;copy.spacing=5;let heading=label(feature.title,18);heading.font = .systemFont(ofSize:18,weight:.semibold);let detail=label(feature.description,14);detail.textColor=NSColor(white:0.92,alpha:1);for text in [heading,detail]{text.preferredMaxLayoutWidth=498;text.widthAnchor.constraint(equalToConstant:498).isActive=true;copy.addArrangedSubview(text)}
   let row=NSStackView(views:[icon,copy]);row.orientation = .horizontal;row.alignment = .top;row.spacing=18;row.widthAnchor.constraint(equalToConstant:548).isActive=true;rows.addArrangedSubview(row)
  }
  if let index=rows.arrangedSubviews.firstIndex(of:toggle) {
   for view in rows.arrangedSubviews.dropFirst(index+1) {view.isHidden=true}
  }
  let scroll=NSScrollView(frame:NSRect(x:0,y:0,width:548,height:320));scroll.drawsBackground=false;scroll.hasVerticalScroller=true;scroll.autohidesScrollers=true;scroll.borderType = .noBorder;rows.layoutSubtreeIfNeeded();rows.frame=NSRect(x:0,y:0,width:548,height:max(320,rows.fittingSize.height));scroll.documentView=rows;scroll.widthAnchor.constraint(equalToConstant:548).isActive=true;scroll.heightAnchor.constraint(equalToConstant:320).isActive=true;scroll.contentView.scroll(to:NSPoint(x:0,y:rows.isFlipped ? 0:max(0,rows.frame.height-320)));form.addArrangedSubview(scroll);let finish=button("Continuar",#selector(finishNews));finish.keyEquivalent="\r";form.addArrangedSubview(footer(finish));expand()
 }
 @objc private func finishNews(){
  acknowledgeNews();newsAcknowledged=true;completed=true
  if initialSetup && onLayoutChoice != nil{chooseLayout()}else{finishWithEffect()}
 }
 @objc private func chooseLayout(){
  phase="layout";clearForm();permissionStatus=nil;form.spacing=18
  music.muted=UserDefaults.standard.bool(forKey:Self.setupMusicMutedKey)
  let title=label("¿Cómo empezamos?",30);title.font = .systemFont(ofSize:30,weight:.semibold)
  form.addArrangedSubview(title)
  let choices=NSStackView();choices.orientation = .horizontal;choices.alignment = .top;choices.spacing=16;choices.distribution = .fillEqually
  for clean in [false,true]{
   let tile=NSStackView();tile.orientation = .vertical;tile.alignment = .leading;tile.spacing=9
   tile.widthAnchor.constraint(equalToConstant:266).isActive=true
   let asset=clean ? "onboarding-clean":"onboarding-default"
   let image=NSImageView();image.imageScaling = .scaleProportionallyUpOrDown
   if let url=Bundle.main.url(forResource:asset,withExtension:"png"){image.image=NSImage(contentsOf:url)}
   image.widthAnchor.constraint(equalToConstant:266).isActive=true;image.heightAnchor.constraint(equalToConstant:142).isActive=true
   image.wantsLayer=true;image.layer?.cornerRadius=10;image.layer?.masksToBounds=true
   tile.addArrangedSubview(image)
   let select=button(clean ? "Limpio":"Por defecto",#selector(selectLayout(_:)));select.tag=clean ? 1:0
   tile.addArrangedSubview(select)
   let description=label(clean ? "Tu fondo, dos espectros y espacio para añadir lo que quieras.":"La plantilla de WirePulse. Puedes cambiarla más adelante.")
   description.preferredMaxLayoutWidth=254;description.widthAnchor.constraint(equalToConstant:254).isActive=true
   tile.addArrangedSubview(description);choices.addArrangedSubview(tile)
  }
  form.addArrangedSubview(choices)
  let mute=button(musicLabel,#selector(toggleMusic));musicButton=mute;form.addArrangedSubview(mute)
  expand()
 }
 @objc private func selectLayout(_ sender:NSButton){
  cleanLayout=sender.tag==1;phase="tour";clearForm();form.spacing=18
  let invitation=NSStackView();invitation.orientation = .vertical;invitation.alignment = .centerX;invitation.spacing=18
  invitation.widthAnchor.constraint(equalToConstant:548).isActive=true
  let title=label("¿Quieres aprender a usar WirePulse?",30);title.alignment = .center;title.font = .systemFont(ofSize:30,weight:.semibold)
  invitation.addArrangedSubview(title);invitation.addArrangedSubview(label("🤔",92))
  let accept=button("Sí, hazme un tour",#selector(acceptTour));accept.keyEquivalent="\r"
  let actions=NSStackView(views:[accept,button("Nah, ya lo descubro yo",#selector(skipTour))]);actions.orientation = .horizontal;actions.spacing=12
  invitation.addArrangedSubview(actions);form.addArrangedSubview(invitation)
  form.addArrangedSubview(footer(button("Atrás",#selector(chooseLayout))))
  expand()
 }
 @objc private func acceptTour(){finishLayoutChoice(tour:true)}
 @objc private func skipTour(){finishLayoutChoice(tour:false)}
 private func finishLayoutChoice(tour:Bool){layoutChoice=(cleanLayout,tour);completed=true;finishWithEffect()}

 private func finishWithEffect(){guard !finishing else{return};finishing=true;music.stop();guard audioEnabled,let url=Bundle.main.url(forResource:"Shutdown",withExtension:"wav") else{window.close();return};do{player=try AVAudioPlayer(contentsOf:url);player?.play()}catch{};DispatchQueue.main.asyncAfter(deadline:.now()+0.6){[weak self] in self?.window.close()}}
 func windowShouldClose(_ sender:NSWindow)->Bool{guard expanded else{return true};if phase=="news" && !finishing{finishNews()}else{finishWithEffect()};return false}
 func windowWillClose(_ notification:Notification){timer?.invalidate();timer=nil;player?.stop();player=nil;music.stop();Self.active=false;onFinish();if let layoutChoice{onLayoutChoice?(layoutChoice.clean,layoutChoice.tour)}}
}

final class DesktopSplashView:NSView {
 private let logo=NSImageView()
 private let title:WelcomeName
 private let message:Bool
 private let start:Double
 private var timer:Timer?
 var centerArea:CGRect {
  let width=message ? min(bounds.width*0.9,900):300
  return CGRect(x:bounds.midX-width/2,y:bounds.midY-110,width:width,height:220)
 }

 init(frame:CGRect,start:Double,caption:String?=nil,finish:@escaping()->Void){
  self.start=start
  message=caption != nil
  title=WelcomeName(labelWithString:caption ?? "WirePulse")
  super.init(frame:frame)
  autoresizingMask=[.width,.height]
  logo.image=NSImage(named:NSImage.applicationIconName)
  logo.imageScaling = .scaleProportionallyUpOrDown
  title.alignment = .center
  title.font = .systemFont(ofSize:30,weight:.bold)
  title.textColor = .white
  if !message{addSubview(logo)};addSubview(title)
  let timer=Timer(timeInterval:1/60,repeats:true){[weak self] timer in
   guard let self=self else {timer.invalidate();return}
   let elapsed=ProcessInfo.processInfo.systemUptime-self.start
   self.title.reveal=min(1,max(0,elapsed/3.068))
   self.alphaValue=min(1,max(0,(6.136-elapsed)/0.45))
   if elapsed>=6.136 {timer.invalidate();finish()}
  }
  RunLoop.main.add(timer,forMode:.common)
  self.timer=timer
 }
 required init?(coder:NSCoder){fatalError()}
 deinit {timer?.invalidate()}
 override func layout(){
  super.layout()
  logo.frame=CGRect(x:bounds.midX-55,y:bounds.midY-14,width:110,height:110)
  if message{
   let width=centerArea.width
   let size=min(48,max(12,width*0.058))
   title.font = .systemFont(ofSize:size,weight:.bold)
   let measured=title.intrinsicContentSize.width
   if measured>width{title.font = .systemFont(ofSize:size*width/measured,weight:.bold)}
   let height=title.intrinsicContentSize.height
   title.frame=CGRect(x:bounds.midX-width/2,y:bounds.midY-height/2,width:width,height:height)
  }else{title.frame=CGRect(x:bounds.midX-150,y:bounds.midY-66,width:300,height:48)}
 }
}
