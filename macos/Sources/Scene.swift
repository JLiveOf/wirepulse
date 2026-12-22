import AppKit
import Combine
import MetalKit
import SwiftUI
import WebKit

struct SceneItem: Codable, Identifiable, Equatable {
  var id = UUID().uuidString, kind = "orb", name = "Orbe"
  var rotation = 0.0
  var orbMode = "original", spectrumMode = "original", audioChannel = "both"
  var hideMissingLyrics = false
  var backgroundMode = "stars", mediaPulse = false
  var soundBasedPulse = false
  var mediaPulseIntensity = 45.0, mediaDim = 0.0, coverBrightness = 80.0
  var gradientSpeed = 1.0
  var isBackground: Bool {kind == "background"}
  var mediaBackground: Bool {kind == "background" && backgroundMode == "media"}
  var renderingKind: String {kind == "background" ? backgroundMode : kind}
  var imageOrb: Bool {kind == "orb" && orbMode == "image"}
  var carriesAsset: Bool {mediaBackground || ["image","widget","orb"].contains(kind)}
  var flipX = false, flipY = false
  var x = 0.35, y = 0.3, width = 0.3, height = 0.4
  var visible = true, locked = false, keepAspect = true, opacity = 1.0
  var asset = "", text = "Tu texto", font = "System", color = "#ffffff"
  var gradients=[String:GradientSpec]()
  var textSize=0.0,textSpeed=1.0,textDistance=12.0
  var textBold=false,textItalic=false,textAlign="center",textAnimation="none"
  var style = [String: SceneValue]()
  static let materials=["stars","neko","mesh","aurora"]
  static let dialKeys=["bgbpm","bgreact","bgcollision","bgopacity","bgsize","bgspin","bgwave","bgcurtain","bgdensity","bgspacing","bgline","bgspeed","bgdirection","bgboost"]
  static let storedKeys=Set((materials+["particles"]).flatMap{ mode in (dialKeys+["saved"]).map{mode+"."+$0} })
  static let paletteKeys=Set(["stars","mesh","neko","aurora"].flatMap{[$0+".bgbase",$0+".bgcolor"]})
  mutating func selectBackground(_ mode:String){
    guard mode != backgroundMode else{return}
    let first = mode=="aurora" && style["aurora.saved"]==nil && style["aurora.bgcolor"]==nil && gradients["aurora.bgcolor"]==nil
    let materials=Self.materials
    if materials.contains(backgroundMode){
      for key in ["bgbase","bgcolor"]{style[backgroundMode+"."+key]=style.removeValue(forKey:key)}
      for key in ["bgbase","bgcolor"]{gradients[backgroundMode+"."+key]=gradients.removeValue(forKey:key)}
    }
    if materials.contains(mode){
      for key in ["bgbase","bgcolor"]{
        if case .string(let hex)=style.removeValue(forKey:mode+"."+key),[7,9].contains(hex.utf8.count),
           hex.first=="#",hex.dropFirst().allSatisfy({$0.isHexDigit}){style[key] = .string(hex)}
      }
      if mode=="neko",style["bgbase"]==nil{style["bgbase"] = .string("#005DFF")}
      for key in ["bgbase","bgcolor"]{if let saved=gradients.removeValue(forKey:mode+"."+key){gradients[key]=saved}}
    }
    if materials.contains(backgroundMode){
      style[backgroundMode+".saved"] = .bool(true)
      for key in Self.dialKeys {style[backgroundMode+"."+key]=style.removeValue(forKey:key)}
    }
    backgroundMode=mode
    if materials.contains(mode){
      for key in Self.dialKeys {
        let saved=style.removeValue(forKey:mode+"."+key)
        let legacy=mode=="aurora" ? nil : style.removeValue(forKey:"particles."+key)
        style[key]=saved ?? legacy ?? Configuration.defaults[key].map{.number($0)}
      }
    }
    guard first else{return}
    auroraDials()
    style["bgreact"] = .bool(true)
    style["bgcolor"] = .string("#FFFFFF")
    gradients["bgcolor"]=GradientSpec(enabled:true,end:"#007AFF",angle:171,stops:[GradientPoint(offset:0,color:"#FFFFFF"),GradientPoint(offset:71.0/72,color:"#00F8FF")],animated:true,linearMotion:true,reverse:false,speed:1)
  }
  private mutating func auroraDials(){
    style["bgopacity"] = .number(0.5);style["bgwave"] = .number(1.35);style["bgcurtain"] = .number(0.35)
    style["bgspeed"] = .number(28);style["bgboost"] = .number(8)
  }
  mutating func restoreDials() {
    let defaults = SceneItem()
    // Legacy numeric controls are stored in style. Preserve switches and content.
    for control in controls {
      if case .slider = control.kind, let value = Configuration.defaults[control.id] {
        style[control.id] = .number(value)
      }
    }
    opacity = defaults.opacity
    rotation = defaults.rotation
    textSize = defaults.textSize
    textSpeed = defaults.textSpeed
    textDistance = defaults.textDistance
    mediaDim = defaults.mediaDim
    mediaPulseIntensity = defaults.mediaPulseIntensity
    coverBrightness = defaults.coverBrightness
    gradientSpeed = defaults.gradientSpeed
    let aurora=renderingKind=="aurora"
    if aurora{auroraDials()}
    for key in Array(gradients.keys) where !key.contains("."){
      gradients[key]?.angle = aurora && key=="bgcolor" ? 171 : 0
      gradients[key]?.speed = 1
    }
  }
  mutating func cleanEffects(){textSize=textSize.isFinite ? min(512,max(0,textSize)):0;textSpeed=textSpeed.isFinite ? min(5,max(0.1,textSpeed)):1;textDistance=textDistance.isFinite ? min(200,max(0,textDistance)):12;if !TextMotion.modes.contains(textAnimation){textAnimation="none"};if !["left","center","right"].contains(textAlign){textAlign="center"};gradients=Dictionary(uniqueKeysWithValues:gradients.prefix(32).map{($0.key,$0.value.cleaned())})}
  mutating func normalizeModes() {
    if !["stars","mesh","neko","aurora","gaia","cover","custom","media","desktop"].contains(backgroundMode) {backgroundMode="stars"}
    if !["original","minimal"].contains(spectrumMode) {spectrumMode="original"}
    if !["original","image"].contains(orbMode) {orbMode="original"}
    if !["both","left","right"].contains(audioChannel) {audioChannel="both"}
    gradientSpeed = gradientSpeed.isFinite ? min(3,max(0.1,gradientSpeed)) : 1
    coverBrightness = coverBrightness.isFinite ? min(100,max(0,coverBrightness)) : 80
    if isBackground {
      x=0; y=0; width=1; height=1; rotation=0
      mediaDim = mediaDim.isFinite ? min(100,max(0,mediaDim)) : 0
      mediaPulseIntensity = mediaPulseIntensity.isFinite ? min(100,max(0,mediaPulseIntensity)) : 45
    }
  }
  func rect(_ size: CGSize) -> CGRect {
    if isBackground {return CGRect(origin:.zero,size:size)}
    return CGRect(
      x: x * size.width, y: y * size.height, width: width * size.width, height: height * size.height
    )
  }
  mutating func setRect(_ r: CGRect, _ size: CGSize) {
    guard !isBackground else {
      x=0; y=0; width=1; height=1
      return
    }
    x = r.minX / size.width
    y = r.minY / size.height
    width = r.width / size.width
    height = r.height / size.height
  }
}
extension SceneItem {
  enum CodingKeys: String, CodingKey {
    case id, kind, name, x, y, width, height, visible, locked, keepAspect, opacity, asset, text,
      font, color, style, rotation, hideMissingLyrics, backgroundMode, mediaPulse, soundBasedPulse, mediaPulseIntensity, mediaDim, coverBrightness, gradientSpeed, orbMode, spectrumMode, audioChannel, flipX, flipY, gradients,textSize,textBold,textItalic,textAlign,textAnimation,textSpeed,textDistance
  }
  init(from decoder: Decoder) throws {
    self.init()
    let c = try decoder.container(keyedBy: CodingKeys.self)
    id = try c.decodeIfPresent(String.self, forKey: .id) ?? id
    kind = try c.decodeIfPresent(String.self, forKey: .kind) ?? kind
    name = try c.decodeIfPresent(String.self, forKey: .name) ?? name
    x = try c.decodeIfPresent(Double.self, forKey: .x) ?? x
    y = try c.decodeIfPresent(Double.self, forKey: .y) ?? y
    width = try c.decodeIfPresent(Double.self, forKey: .width) ?? width
    height = try c.decodeIfPresent(Double.self, forKey: .height) ?? height
    rotation = try c.decodeIfPresent(Double.self, forKey: .rotation) ?? 0
    hideMissingLyrics = try c.decodeIfPresent(Bool.self,forKey:.hideMissingLyrics) ?? false
    backgroundMode = try c.decodeIfPresent(String.self,forKey:.backgroundMode) ?? "stars"
    soundBasedPulse = try c.decodeIfPresent(Bool.self,forKey:.soundBasedPulse) ?? false
    mediaPulse = try c.decodeIfPresent(Bool.self,forKey:.mediaPulse) ?? false
    mediaPulseIntensity = try c.decodeIfPresent(Double.self,forKey:.mediaPulseIntensity) ?? 45
    mediaDim = try c.decodeIfPresent(Double.self,forKey:.mediaDim) ?? 0
    coverBrightness = try c.decodeIfPresent(Double.self,forKey:.coverBrightness) ?? 80
    gradientSpeed = try c.decodeIfPresent(Double.self,forKey:.gradientSpeed) ?? 1
    orbMode = try c.decodeIfPresent(String.self, forKey:.orbMode) ?? "original"
    spectrumMode = try c.decodeIfPresent(String.self, forKey:.spectrumMode) ?? "original"
    audioChannel = try c.decodeIfPresent(String.self, forKey:.audioChannel) ?? "both"
    flipX = try c.decodeIfPresent(Bool.self, forKey: .flipX) ?? false
    flipY = try c.decodeIfPresent(Bool.self, forKey: .flipY) ?? false
    visible = try c.decodeIfPresent(Bool.self, forKey: .visible) ?? true
    locked = try c.decodeIfPresent(Bool.self, forKey: .locked) ?? false
    keepAspect = try c.decodeIfPresent(Bool.self, forKey: .keepAspect) ?? true
    opacity = try c.decodeIfPresent(Double.self, forKey: .opacity) ?? 1
    asset = try c.decodeIfPresent(String.self, forKey: .asset) ?? ""
    text = try c.decodeIfPresent(String.self, forKey: .text) ?? "Tu texto"
    font = try c.decodeIfPresent(String.self, forKey: .font) ?? "System"
    color = try c.decodeIfPresent(String.self, forKey: .color) ?? "#ffffff"
    gradients=try c.decodeIfPresent([String:GradientSpec].self,forKey:.gradients) ?? [:]
    textSize=try c.decodeIfPresent(Double.self,forKey:.textSize) ?? 0
    textBold=try c.decodeIfPresent(Bool.self,forKey:.textBold) ?? false
    textItalic=try c.decodeIfPresent(Bool.self,forKey:.textItalic) ?? false
    textAlign=try c.decodeIfPresent(String.self,forKey:.textAlign) ?? "center"
    textAnimation=try c.decodeIfPresent(String.self,forKey:.textAnimation) ?? "none"
    textSpeed=try c.decodeIfPresent(Double.self,forKey:.textSpeed) ?? 1
    textDistance=try c.decodeIfPresent(Double.self,forKey:.textDistance) ?? 12
    style = try c.decodeIfPresent([String: SceneValue].self, forKey: .style) ?? [:]
    normalizeModes()
  }
}
enum SceneValue: Codable, Equatable {
  case number(Double)
  case string(String)
  case bool(Bool)
  init(from decoder: Decoder) throws {
    let c = try decoder.singleValueContainer()
    if let b = try? c.decode(Bool.self) {
      self = .bool(b)
    } else if let n = try? c.decode(Double.self) {
      self = .number(n)
    } else {
      self = .string(try c.decode(String.self))
    }
  }
  func encode(to encoder: Encoder) throws {
    var c = encoder.singleValueContainer()
    switch self {
    case .number(let n): try c.encode(n)
    case .string(let s): try c.encode(s)
    case .bool(let b): try c.encode(b)
    }
  }
}
struct SceneDocument: Codable, Equatable {
  static func startingLayout(clean:Bool)->SceneDocument? {
    guard var layout=createDefault() else{return nil}
    if clean{layout.items.removeAll{!$0.isBackground && $0.kind != "spectrum"}}
    return layout
  }
  static func createDefault()->SceneDocument? {
    guard let url=Bundle.main.url(forResource:"default-scene",withExtension:"json"),
          let data=try? Data(contentsOf:url) else {return nil}
    return try? JSONDecoder().decode(SceneDocument.self,from:data)
  }
  var version = 1, items = [SceneItem]()

  init(items: [SceneItem] = []) {
    self.items = items
  }

  init(from decoder: Decoder) throws {
    let container = try decoder.container(keyedBy: CodingKeys.self)
    version = try container.decode(Int.self, forKey: .version)
    items = try container.decode([SceneItem].self, forKey: .items)
    for index in items.indices {
      let item = items[index]
      if ["stars", "mesh"].contains(item.kind), abs(item.x) < 0.001, abs(item.y) < 0.001,
         abs(item.width - 1) < 0.001, abs(item.height - 1) < 0.001, abs(item.rotation) < 0.001 {
        items[index].kind = "background"
        items[index].backgroundMode = item.kind
        items[index].name = L10n.text("Fondo")
        items[index].normalizeModes()
      }
    }
    let background = items.last { $0.isBackground && $0.visible && $0.opacity > 0 }
      ?? items.last { $0.isBackground }
    if let background {
      items.removeAll { $0.isBackground }
      items.insert(background, at: 0)
    }
  }
  static let kinds = [
    ("orb", "Orbe"), ("spectrum", "Espectro"), ("card", "Tarjeta musical"), ("clock", "Reloj"),
    ("background", "Fondo"), ("stars", "Estrellas"), ("mesh", "Malla animada"), ("image", "Imagen / GIF"), ("text", "Texto"),
    ("avatar", "Avatar 3D"), ("widget", "Widget HTML"), ("lyrics", "Letras"),
  ]
  static let addableKinds = kinds.filter { $0.0 != "background" && $0.0 != "stars" && $0.0 != "mesh" }
  static let layoutKeys: Set<String> = [
    "sphereX", "sphereY", "radius", "spectrumX", "spectrumY", "spectrumWidth", "spectrumHeight",
    "cardX", "cardY", "cardscale", "clockX", "clockY", "clocksize",
  ]
  static func make(_ kind: String, _ c: Configuration, _ size: CGSize) -> SceneItem {
    var item = SceneItem()
    item.kind = kind
    item.gradients=c.gradients;item.name = L10n.text(kinds.first { $0.0 == kind }?.1 ?? kind)
    item.font = c.clockFont
    item.style = c.values.mapValues { .number($0) }.merging(c.colors.mapValues { .string($0) }) {
      _, new in new
    }
    if kind == "lyrics" {
      item.x=0.325;item.y=0.325
      item.width=0.35;item.height=0.35
      item.color=c.color("wirecolor").hex
      return item
    }
    let h =
      size.height
      * (kind == "spectrum"
        ? 0.6
        : kind == "orb"
          ? 0.32 : kind == "card" ? 0.18 : kind == "clock" || kind == "text" ? 0.08 : 0.35)
    let w =
      kind == "orb" ? h : size.width * (kind == "spectrum" ? 0.15 : kind == "card" ? 0.4 : 0.3)
    item.setRect(
      CGRect(x: (size.width - w) / 2, y: (size.height - h) / 2, width: w, height: h), size)
    if kind == "background" { item.setRect(CGRect(origin:.zero,size:size),size) }
    return item
  }
  mutating func migrateMedia(path:String,dim:Double) {
    guard !path.isEmpty, !items.contains(where: { $0.mediaBackground }), (items.count < 256 || items.contains(where: { $0.isBackground })) else {return}
    var layer = SceneItem()
    layer.kind = "background"
    layer.name = L10n.text("Foto/Video")
    layer.backgroundMode = "media"
    layer.asset = path
    layer.mediaDim = dim
    layer.x = 0; layer.y = 0; layer.width = 1; layer.height = 1
    items.removeAll { $0.isBackground }
    items.insert(layer,at:0)
  }
  static func migrate(_ c: Configuration, _ size: CGSize) -> SceneDocument {
    var doc = SceneDocument()
    let w = size.width
    let h = size.height
    let r = h * c.n("radius") / 100
    func add(_ kind: String, _ rect: CGRect, _ visible: Bool, _ locked: Bool = false) {
      var item = make(kind, c, size)
      item.setRect(rect, size)
      item.visible = visible
      item.locked = locked
      doc.items.append(item)
    }
    add("background", CGRect(origin: .zero, size: size), c.on("bgshow"))
    doc.items[0].backgroundMode = [1:"mesh",2:"neko",3:"aurora"][Int(c.n("bgstyle"))] ?? "stars"
    add(
      "orb",
      CGRect(
        x: w * c.n("sphereX") / 100 - r, y: h * c.n("sphereY") / 100 - r, width: r * 2,
        height: r * 2), c.on("sphere"))
    add(
      "spectrum",
      CGRect(
        x: w * c.n("spectrumX") / 100, y: h * c.n("spectrumY") / 100,
        width: w * c.n("spectrumWidth") / 100, height: h * c.n("spectrumHeight") / 100),
      c.on("spectrum"))
    let scale = c.n("cardscale")
    let cw = min(850, max(260, w * 0.44)) * scale
    let ch = max(130, h * 0.21) * scale
    add(
      "card",
      CGRect(
        x: c.topCentered ? (w - cw) / 2 : w * c.n("cardX") / 100,
        y: c.topCentered ? h * c.topMargin / 100 : h - h * c.n("cardY") / 100 - ch, width: cw,
        height: ch), c.on("card"))
    let cs = c.n("clocksize")
    add(
      "clock",
      CGRect(
        x: max(0, w * c.n("clockX") / 100 - cs * 1.8),
        y: max(0, h * c.n("clockY") / 100 - cs * 0.7), width: cs * 3.6, height: cs * 1.4),
      c.on("clockshow"))
    doc.migrateMedia(path:c.backgroundPath,dim:c.n("dim"))
    return doc
  }
}
final class SceneRoot: NSView {
  override var isFlipped: Bool { true }
  private(set) var config: Configuration
  let audio: SystemAudio, media: NowPlaying
  weak var lender: WallpaperSurface?
  func bind(_ source:Configuration, paused:Bool) {
    config=source
    suspended=paused
    for node in nodes.values { node.root=source }
    subscription=source.objectWillChange.sink { [weak self] _ in
      DispatchQueue.main.async { self?.refresh() }
    }
    refresh()
  }
  func leaveEditor() {
    pause(true)
    lender?.restore(self)
    lender=nil
  }
  private var captureIDs:Set<String>?
  func filterCapture(_ ids:Set<String>?) {
    captureIDs=ids
    for item in config.scene?.items ?? []{nodes[item.id]?.isHidden = !item.visible || !(ids?.contains(item.id) ?? true)}
  }
  private var nodes = [String: SceneNode](), subscription: AnyCancellable?
  private var orderedIDs=[String](),suspended=false
  init(frame: NSRect, config: Configuration, audio: SystemAudio, media: NowPlaying) {
    self.config = config
    self.audio = audio
    self.media = media
    super.init(frame: frame)
    wantsLayer = true
    subscription = config.objectWillChange.sink { [weak self] _ in
      DispatchQueue.main.async { self?.refresh() }
    }
    refresh()
  }
  required init?(coder: NSCoder) { fatalError() }
  override func layout() {
    super.layout()
    refresh()
  }
  var splashArea: CGRect? {didSet {refresh()}}
  func refresh() {
    guard let doc = config.scene else { return }
    let ids = Set(doc.items.map { $0.id })
    for (id, node) in nodes where !ids.contains(id) {
      node.removeFromSuperview()
      nodes.removeValue(forKey: id)
    }
    let layers = doc.items.filter{$0.kind == "background"} + doc.items.filter{$0.kind != "background"}
    let orderChanged=orderedIDs != layers.map(\.id);orderedIDs=layers.map(\.id)
    var previous: NSView?
    for item in layers {
      let node: SceneNode
      if let existing = nodes[item.id] {
        node = existing
      } else {
        node = SceneNode(config: config, audio: audio, media: media)
        nodes[item.id] = node
      }
      let geometry=item.kind == "background" ? bounds : item.rect(bounds.size)
      // Keep the SwiftUI music card in an unrotated AppKit layout coordinate
      // space. The backing layer rotates the finished card about its center.
      let cardRotation = item.kind == "card"
      let angle = cardRotation ? 0 : item.rotation
      if node.sceneRect != geometry || node.sceneAngle != angle {
        node.frameCenterRotation = 0
        node.frame = geometry
        node.sceneRect = geometry
        node.sceneAngle = angle
      }
      if node.superview !== self || orderChanged
      {
        addSubview(node, positioned: .above, relativeTo: previous)
      }
      var displayed = item
      if let captureIDs,!captureIDs.contains(item.id){displayed.visible=false}
      if let splashArea, !["background","stars","mesh"].contains(item.kind) {
        let angle = item.rotation * Double.pi / 180
        let cosine = CGFloat(abs(cos(angle)))
        let sine = CGFloat(abs(sin(angle)))
        let width = cosine * geometry.width + sine * geometry.height
        let height = sine * geometry.width + cosine * geometry.height
        let envelope=CGRect(x:geometry.midX-width/2,y:geometry.midY-height/2,width:width,height:height)
        if envelope.intersects(splashArea) {displayed.visible=false}
      }
      node.apply(displayed)
      if node.frameCenterRotation != CGFloat(angle) { node.frameCenterRotation = CGFloat(angle) }
      node.suspend(suspended)
      previous = node
    }
  }
  var measuresDrawing:Bool{nodes.values.contains{$0.metal?.isPaused == false}}
  var frameCount:UInt64{nodes.values.compactMap{$0.renderer?.frameCount}.max() ?? 0}
  var fps:Double{nodes.values.compactMap{$0.renderer?.fps}.max() ?? 0}
  func pause(_ paused: Bool) { suspended=paused;for node in nodes.values { node.suspend(paused) } }
}
final class SceneNode: NSView {
  override var isFlipped: Bool { true }
  private var suspended=false
  private let lyricPlayback = LyricPlayback()
  func suspend(_ value:Bool){suspended=value;let offscreen=superview.map{parent in let area=metal.map{$0.convert($0.bounds,to:parent)} ?? convert(bounds,to:parent);return !area.intersects(parent.bounds)} ?? false;let paused=value || root.paused || isHidden || alphaValue<=0 || offscreen
    // The editor covers the original scene. Stop its display links as well as Metal.
    if item?.kind == "lyrics", lyricPlayback.suspended != paused { lyricPlayback.suspended = paused }
    if item?.kind == "clock" || item?.kind == "card" {
      if proxy.paused != paused { proxy.paused = paused }
    }
    (child as? SpatialView)?.paused=paused;widget?.suspend(paused);(child as? BackgroundMedia)?.suspend(paused);(child as? PulsingOrbView)?.setPaused(paused);(child as? AnimatedTextView)?.pause(paused);if metal?.isPaused != paused{metal?.isPaused=paused};(child as? TimedImageView)?.suspend(paused)}
  var sceneRect=CGRect.null,sceneAngle=Double.nan
  var root: Configuration
  let proxy: Configuration, audio: SystemAudio, media: NowPlaying
  var metal: MTKView?, renderer: WallpaperRenderer?, widget: NativeWidget?
  private var item: SceneItem?, signature = "", child: NSView?, previousSize = CGSize.zero,
    previousFrame = CGRect.null
  init(config: Configuration, audio: SystemAudio, media: NowPlaying) {
    root = config
    proxy = config.preview()
    proxy.scene = nil
    self.audio = audio
    self.media = media
    super.init(frame: .zero)
    wantsLayer = true
    layer?.masksToBounds = true
  }
  required init?(coder: NSCoder) { fatalError() }
  override func viewDidMoveToWindow() {
    super.viewDidMoveToWindow()
    if item?.renderingKind=="desktop" {loadSystemWallpaper()}
  }
  private func loadSystemWallpaper() {
    guard let screen=window?.screen,let background=child as? BackgroundMedia else {return}
    background.load(NSWorkspace.shared.desktopImageURL(for:screen)?.path ?? "")
  }
  func apply(_ input: SceneItem) {var next=input;next.cleanEffects()
    clipsToBounds = next.kind != "orb" && next.kind != "card"
    layer?.masksToBounds = clipsToBounds
    if isHidden == next.visible{isHidden = !next.visible}
    // MTKView owns its drawable layer. Mirror spectrum vertices in its
    // viewport so AppKit clipping and hit testing keep their original bounds.
    let spectrum = next.kind == "spectrum"
    proxy.spectrumFlipX = spectrum && next.flipX
    proxy.spectrumFlipY = spectrum && next.flipY
    updateMirroring(next)
    if alphaValue != next.opacity{alphaValue = next.opacity}
    let renderKind = next.renderingKind
    let material=["stars","mesh","neko","aurora"].contains(renderKind)
    var base:String?=renderKind=="neko" ? "#005DFF" : nil
    if material,case .string(let hex)=next.style["bgbase"]{base=hex}
    let ramp=material ? next.gradients["bgbase"] : nil
    layer?.backgroundColor=ramp?.enabled==true ? nil : base.map{NSColor(hex:$0).cgColor}
    rampStart=base ?? "#000000"
    baseRamp=ramp
    updateRamp()
    if ramp?.isMoving==true && rampTimer==nil{
      rampTimer=Timer.scheduledTimer(withTimeInterval:1.0/30,repeats:true){[weak self] timer in
        guard let self=self else{timer.invalidate();return}
        if !self.suspended && !self.root.paused && !self.isHidden && self.window != nil{self.updateRamp()}
      }
    }else if ramp?.isMoving != true{rampTimer?.invalidate();rampTimer=nil}
    let signature = (renderKind=="avatar" ? String(LocalAvatar.revision) : "") + renderKind + "|" + next.orbMode + "|" + (next.carriesAsset ? next.asset : "")
    let rebuild = self.signature != signature
    proxy.visualAudioChannel = next.audioChannel
    proxy.minimalSpectrumColor = next.spectrumMode == "minimal" ? next.color : nil
    var values=root.values,colors=root.colors
    for (key,value) in next.style where !SceneDocument.layoutKeys.contains(key){switch value{case .number(let n):values[key]=n;case .bool(let b):values[key]=b ? 1:0;case .string(let s):colors[key]=s}}
    if !rebuild {for key in SceneDocument.layoutKeys{values[key]=proxy.n(key)}}
    for key in ["sphere","spectrum","card","clockshow","bgshow"]{values[key]=0}
    values[next.kind == "orb" ? "sphere":next.kind == "spectrum" ? "spectrum":next.kind == "card" ? "card":next.kind == "clock" ? "clockshow":"bgshow"]=1
    values["bgstyle"]=(renderKind == "neko" ? 2 : renderKind == "aurora" ? 3 : renderKind == "mesh" ? 1 : 0)
    for key in ["sensitivity","bass","gate","smoothing","fps","unlimitedfps","quality"]{values[key]=root.n(key)}
    if ["pulse","deformation","glow"].contains(where:{proxy.n($0) != (values[$0] ?? 0)}){previousFrame = .null}
    colors["backgroundcolor"]="#000000"
    if proxy.values != values{proxy.values=values};if proxy.colors != colors{proxy.colors=colors}
    if proxy.renderProfile != root.renderProfile{proxy.renderProfile=root.renderProfile}
    if proxy.clockFont != next.font{proxy.clockFont=next.font}
    if next.kind != "clock" && next.kind != "card" && proxy.paused != root.paused{proxy.paused=root.paused}
    if rebuild {
      self.signature = signature;previousSize = .zero;previousFrame = .null
      child?.removeFromSuperview();metal?.isPaused=true;metal=nil;renderer=nil;widget=nil;child=nil
      proxy.scene=nil;proxy.backgroundPath=""
      if next.mediaBackground || renderKind=="desktop" {
        let view = BackgroundMedia(frame:bounds)
        if renderKind=="media" {view.load(next.asset)}
        child = view
      } else if next.kind == "background" && ["cover","custom"].contains(renderKind) {
        child = NSHostingView(rootView: SceneGradientBackground(media:media,audio:audio.analyzer,item:next))
      } else if next.imageOrb {
        child = PulsingOrbView(asset:next.asset,audio:audio.analyzer,config:proxy)
      } else if ["orb", "spectrum", "stars", "mesh", "neko", "aurora"].contains(renderKind),
        let device = MTLCreateSystemDefaultDevice(),
        let renderer = try? WallpaperRenderer(
          config: proxy, analyzer: audio.analyzer, device: device, media: media)
      {
        let view = MTKView(frame: bounds, device: device)
        view.colorPixelFormat = .bgra8Unorm
        view.autoResizeDrawable = false
        view.framebufferOnly = true
        view.layer?.isOpaque = false
        view.clearColor = MTLClearColorMake(0, 0, 0, 0)
        renderer.transparent = true
        view.delegate = renderer
        self.renderer = renderer
        metal = view
        child = view
        proxy.values[
          next.kind == "orb" ? "sphere" : next.kind == "spectrum" ? "spectrum" : "bgshow"] = 1
        proxy.values["bgstyle"] = (renderKind == "neko" ? 2 : renderKind == "aurora" ? 3 : renderKind == "mesh" ? 1 : 0)
      } else if next.kind == "image" {
        let view = TimedImageView()
        view.load(next.asset)
        view.imageScaling = .scaleAxesIndependently
        child = view
      } else if next.kind == "lyrics" {
        child = NSHostingView(rootView:SceneLyricsView(media:media,config:root,playback:lyricPlayback,item:next))
      } else if next.kind == "text" {
        let view = AnimatedTextView()
        view.update(next)
        child = view
      } else if next.kind == "clock" {
        proxy.values["clockshow"] = 1
        child = NSHostingView(rootView: ClockOverlay(config: proxy))
      } else if next.kind == "card" {
        proxy.values["card"] = 1
        child = NSHostingView(rootView: SceneMusicCard(audio: audio, config: proxy, media: media))
      } else if renderKind=="gaia" || next.kind=="avatar" {
        let spatial=SpatialView(item:next,audio:audio,media:media);spatial.sharing=root.sharing;child=spatial
      } else if next.kind == "widget" {
        let view = NativeWidget(path: next.asset, audio: audio, media: media)
        widget = view
        child = view
      }
      if let child = child {
        child.frame = bounds
        child.autoresizingMask = [.width, .height]
        addSubview(child)
      }
    }
    (child as? SpatialView)?.item=next
    if item?.font != next.font{previousSize = .zero}
    item = next
    if proxy.gradients != next.gradients{proxy.gradients=next.gradients}
    (child as? AnimatedTextView)?.update(next)
    (child as? PulsingOrbView)?.update(channel:next.audioChannel,strength:proxy.n("pulse"))
    if rebuild && renderKind=="desktop" {loadSystemWallpaper()}
    (child as? BackgroundMedia)?.setEffects(dim:next.mediaDim/100,pulse:next.mediaPulse ? next.mediaPulseIntensity/100 : 0,audio:audio.analyzer)
    if let host = child as? NSHostingView<SceneGradientBackground>, host.rootView.item != next {
      host.rootView = SceneGradientBackground(media:media,audio:audio.analyzer,item:next)
    }
    if let host = child as? NSHostingView<SceneLyricsView>, host.rootView.item != next {
      host.rootView = SceneLyricsView(media:media,config:root,playback:lyricPlayback,item:next)
    }
    suspend(suspended)
    if let text=child as? NSTextField {
      if text.stringValue != next.text{text.stringValue=next.text;previousSize = .zero}
      if text.textColor?.hex != NSColor(hex:next.color).hex{text.textColor=NSColor(hex:next.color)}
    }
    configureGeometry()
  }
  private let rampLayer=CAGradientLayer()
  private var baseRamp:GradientSpec?,rampStart="#000000",rampTimer:Timer?
  private func updateRamp(){
    guard let ramp=baseRamp,ramp.enabled else{rampLayer.removeFromSuperlayer();return}
    let w=max(1,bounds.width),h=max(1,bounds.height)
    let (a,b,colors)=ramp.drawingGradient(rampStart,w,h)
    CATransaction.begin();CATransaction.setDisableActions(true)
    if rampLayer.superlayer==nil{layer?.insertSublayer(rampLayer,at:0)}
    rampLayer.frame=bounds
    rampLayer.startPoint=CGPoint(x:a.x/w,y:a.y/h)
    rampLayer.endPoint=CGPoint(x:b.x/w,y:b.y/h)
    rampLayer.colors=colors.map{NSColor(hex:$0.color).cgColor}
    rampLayer.locations=colors.map{NSNumber(value:$0.offset)}
    CATransaction.commit()
  }
  override func layout() {
    super.layout();updateRamp()
    configureGeometry()
  }
  private var previousRotation=Double.nan
  private func updateMirroring(_ item:SceneItem){
    let horizontal=item.kind != "spectrum" && item.flipX
    let vertical=item.kind != "spectrum" && item.flipY
    var affine=CGAffineTransform(translationX:horizontal ? bounds.width:0,y:vertical ? bounds.height:0)
      .scaledBy(x:horizontal ? -1:1,y:vertical ? -1:1)
    // AppKit owns the backing layer's transform and can reset it on a frame
    // change. Rotate hosted card content without rotating its AppKit frame.
    if item.kind == "card", item.rotation != 0 {
      let rotation = CGAffineTransform(translationX: bounds.midX, y: bounds.midY)
        .rotated(by: CGFloat(item.rotation * .pi / 180))
        .translatedBy(x: -bounds.midX, y: -bounds.midY)
      affine = affine.concatenating(rotation)
    }

    CATransaction.begin();CATransaction.setDisableActions(true)
    layer?.sublayerTransform=CATransform3DMakeAffineTransform(affine)
    CATransaction.commit()
  }
  private func configureGeometry() {
    guard let item = item, bounds.size != previousSize || frame != previousFrame || item.rotation != previousRotation else { return }
    updateMirroring(item)
    previousRotation=item.rotation
    previousFrame = frame
    previousSize = bounds.size
    if item.kind == "orb", let metal = metal {
      let radius = Double(min(bounds.width, bounds.height)) / 2
      let reach =
        radius * (1 + proxy.n("pulse")) * (1 + 0.38 * proxy.n("deformation")) + proxy.n("glow") + 4
      let viewport=superview?.bounds ?? frame.insetBy(dx:-reach,dy:-reach)
      let nominal=item.rect(superview?.bounds.size ?? bounds.size)
      var clip=viewport
      if item.rotation != 0 {
        let center=CGPoint(x:nominal.midX,y:nominal.midY),angle = -item.rotation * .pi / 180
        let points=[CGPoint(x:viewport.minX,y:viewport.minY),CGPoint(x:viewport.maxX,y:viewport.minY),CGPoint(x:viewport.minX,y:viewport.maxY),CGPoint(x:viewport.maxX,y:viewport.maxY)].map{p -> CGPoint in let x=p.x-center.x,y=p.y-center.y;return CGPoint(x:center.x+x*cos(angle)-y*sin(angle),y:center.y+x*sin(angle)+y*cos(angle))}
        let x=points.map(\.x),y=points.map(\.y);clip=CGRect(x:x.min()!,y:y.min()!,width:x.max()!-x.min()!,height:y.max()!-y.min()!)
      }
      var canvas=CGRect(x:nominal.midX-reach,y:nominal.midY-reach,width:reach*2,height:reach*2).intersection(clip)
      if canvas.isNull || canvas.width<1 || canvas.height<1 {canvas=CGRect(x:nominal.minX,y:nominal.minY,width:1,height:1)}
      canvas.origin.x-=nominal.minX;canvas.origin.y-=nominal.minY
      metal.autoresizingMask = []
      metal.frame = canvas
      proxy.values["sphereX"] = Double(bounds.midX - canvas.minX) / Double(canvas.width) * 100
      proxy.values["sphereY"] = Double(bounds.midY - canvas.minY) / Double(canvas.height) * 100
      proxy.values["radius"] = radius / Double(canvas.height) * 100
    }
    proxy.values["spectrumX"] = 0
    proxy.values["spectrumY"] = 0
    proxy.values["spectrumWidth"] = 100
    proxy.values["spectrumHeight"] = 100
    proxy.values["clockX"] = 50
    proxy.values["clockY"] = 50
    proxy.values["clocksize"] = max(8, Double(bounds.height) * 0.7)
    if let text = child as? NSTextField {
      text.font =
        item.font == "System"
        ? .systemFont(
          ofSize: max(
            8, bounds.height * 0.65 / Double(max(1, item.text.components(separatedBy: "\n").count)))
        ) : NSFont(name: item.font, size: max(8, bounds.height * 0.65))
    }
  }
}
struct SceneMusicCard: View {
  let audio: SystemAudio
  @ObservedObject var config: Configuration
  @ObservedObject var media: NowPlaying
  func stamp(_ time: Double) -> String {
    let s = max(0, Int(time))
    return String(format: "%d:%02d", s / 60, s % 60)
  }
  var body: some View {
    GeometryReader { g in
      let h = g.size.height
      let p = max(4, h * 0.1)
      VStack(spacing: p * 0.5) {
        HStack(spacing: p) {
          Group {
            if let cover = media.artwork {
              Image(nsImage: cover).resizable().aspectRatio(contentMode: .fill)
            } else {
              Image(systemName: "music.note").resizable().scaledToFit().padding(p)
            }
          }.frame(width: h * 0.55, height: h * 0.55).clipped().cornerRadius(p)
          VStack(alignment: .leading) {
            Text(media.title.isEmpty ? L10n.text("Audio del sistema") : media.title).font(
              .system(size: max(9, h * 0.15), weight: .bold))
            Text(media.artist).font(.system(size: max(8, h * 0.12)))
            Text(media.album).font(.system(size: max(7, h * 0.1))).foregroundStyle(.secondary)
          }.lineLimit(1).frame(maxWidth: .infinity, alignment: .leading)
          ProviderBadge(media:media,audio:audio,size:max(7,h*0.09))
        }
        if media.provider != "AirPlay" {
          let accent = config.gradient("accent")
          let color = config.color("accent")
          VStack(spacing: 4) {
            DisplayFrames(active: !config.paused && (media.playing && media.duration > 0 || accent.isMoving)) { frame in
              let ink = accent.shape(color, at: frame)
              GeometryReader{p in ZStack(alignment:.leading){Capsule().fill(.white.opacity(0.18));Capsule().fill(ink).frame(width:p.size.width*(media.duration>0 ? min(1,media.elapsed()/media.duration):0))}}
            }.frame(height:max(2,h*0.025))
            // Timestamp labels only change once a second. Keep them out of the display link.
            TimelineView(.animation(minimumInterval: 1, paused: !media.playing || config.paused)) { _ in
              let elapsed = media.elapsed()
              HStack {
                Text(stamp(elapsed))
                Spacer()
                Text(media.duration > 0 ? "−" + stamp(media.duration - elapsed) : "—")
              }.font(.system(size: max(7, h * 0.1)))
            }
          }
        }
      }.padding(p).frame(width: g.size.width, height: g.size.height).background(
        .ultraThinMaterial, in: RoundedRectangle(cornerRadius: p * 1.4)
      ).overlay(RoundedRectangle(cornerRadius: p * 1.4).stroke(.white.opacity(0.25)))
        .foregroundStyle(.white).environment(\.colorScheme, .dark)
    }
  }
}
final class NativeWidget: WKWebView, WKNavigationDelegate {
  private var timer: Timer?, root: URL
  private var suspended=false
  func suspend(_ value:Bool){guard suspended != value else{return};suspended=value;if value{let zero="{\"bands\":["+Array(repeating:"0",count:64).joined(separator:",")+"],\"beat\":0,\"bpm\":0,\"playing\":false}";evaluateJavaScript("window.wirepulseAudio="+zero+";window.dispatchEvent(new CustomEvent('wirepulse:audio',{detail:window.wirepulseAudio}));",completionHandler:nil)}}
  init(path: String, audio: SystemAudio, media: NowPlaying) {
    root = SceneAssets.widgetRoot(for:URL(fileURLWithPath:path))
    let config = WKWebViewConfiguration()
    config.mediaTypesRequiringUserActionForPlayback = .all
    config.websiteDataStore = .nonPersistent()
    // WebKit does not expose a public macOS switch for the white page backing.
    // Check the setter before using its compatibility KVC key (also used by Wry).
    if config.responds(to: NSSelectorFromString("_setDrawsBackground:"))
      || config.responds(to: NSSelectorFromString("setDrawsBackground:"))
    {
      config.setValue(false, forKey: "drawsBackground")
    }
    super.init(frame: .zero, configuration: config)
    navigationDelegate = self
    underPageBackgroundColor = .clear
    if responds(to: NSSelectorFromString("_setDrawsBackground:"))
      || responds(to: NSSelectorFromString("setDrawsBackground:"))
    {
      setValue(false, forKey: "drawsBackground")
    }
    let rules = #"[{"trigger":{"url-filter":".*"},"action":{"type":"block"}},{"trigger":{"url-filter":"^file:"},"action":{"type":"ignore-previous-rules"}},{"trigger":{"url-filter":"^data:"},"action":{"type":"ignore-previous-rules"}},{"trigger":{"url-filter":"^blob:"},"action":{"type":"ignore-previous-rules"}},{"trigger":{"url-filter":".*","resource-type":["popup"]},"action":{"type":"block"}}]"#
    WKContentRuleListStore.default().compileContentRuleList(forIdentifier:"WirePulseWidgetOffline-v1",encodedContentRuleList:rules){[weak self] list,_ in
      guard let self,let list else{return}
      self.configuration.userContentController.add(list)
      self.loadFileURL(URL(fileURLWithPath:path),allowingReadAccessTo:self.root)
    }
    timer = Timer.scheduledTimer(withTimeInterval: 0.1, repeats: true) {
      [weak self, weak audio, weak media] _ in
      guard let self = self,!self.suspended,let s = audio?.analyzer.snapshot() else { return }
      let json: [String: Any] = [
        "bands": s.bands, "beat": s.age < 1 ? s.beat : 0,
        "bpm": (media?.tempoBpm ?? 0) > 0 ? media!.tempoBpm : s.bpm, "playing": s.age < 0.4,
      ]
      if let data = try? JSONSerialization.data(withJSONObject: json),
        let text = String(data: data, encoding: .utf8)
      {
        self.evaluateJavaScript(
          "window.wirepulseAudio=" + text
            + ";window.dispatchEvent(new CustomEvent('wirepulse:audio',{detail:window.wirepulseAudio}));",
          completionHandler: nil)
      }
    }
  }
  required init?(coder: NSCoder) { fatalError() }
  deinit { timer?.invalidate() }
  func webView(
    _ webView: WKWebView, decidePolicyFor action: WKNavigationAction,
    decisionHandler: @escaping (WKNavigationActionPolicy) -> Void
  ) {
    guard let url = action.request.url else {
      decisionHandler(.cancel)
      return
    }
    let safe =
      url.isFileURL && url.standardizedFileURL.path.hasPrefix(root.standardizedFileURL.path + "/")
    decisionHandler(action.targetFrame?.isMainFrame == true && safe ? .allow : .cancel)
  }
}

private final class PulsingOrbView: NSView {
  private let image: NSImage?
  private let audio: SpectrumAnalyzer
  private let config: Configuration
  private var bassLevel:Float=0
  private var lastUpdate:Double?
  private var timer: Timer?
  private var channel = "both"
  private var strength = 0.0
  private var scale = 1.0

  init(asset: String, audio: SpectrumAnalyzer, config:Configuration) {
    self.image = NSImage(contentsOfFile:asset)
    self.audio = audio
    self.config = config
    super.init(frame:.zero)
  }
  required init?(coder: NSCoder) { fatalError() }
  deinit { timer?.invalidate() }

  func update(channel:String,strength:Double) {
    self.channel = channel
    self.strength = max(0,strength)
  }

  func setPaused(_ paused: Bool) {
    if paused {
      timer?.invalidate()
      timer = nil
      lastUpdate = nil
    } else if timer == nil {
      let timer = Timer(timeInterval:1/60,repeats:true) { [weak self] _ in self?.refresh() }
      RunLoop.main.add(timer,forMode:.common)
      self.timer = timer
    }
  }

  private func refresh() {
    let snapshot = audio.snapshot()
    let now=ProcessInfo.processInfo.systemUptime
    let dt=now-(lastUpdate ?? now-1/60)
    lastUpdate=now
    let gate=Float(config.n("gate")),sensitivity=Float(config.n("sensitivity")),bass=Float(config.n("bass"))
    let input=snapshot.levels(channel:channel).map { min(1,max(0,$0-gate)*sensitivity*bass) }
    let target=snapshot.age<0.3 ? snapshot.orbBassLevel(input) : 0
    let decay=pow(Float(config.n("smoothing")),Float(dt*60))
    bassLevel=target+(bassLevel-target)*decay
    let next = (1 + strength*Double(bassLevel))/(1 + strength)
    if abs(next-scale) > 0.001 { scale=next; needsDisplay=true }
  }

  override func draw(_ dirtyRect: NSRect) {
    guard let image, image.size.width > 0, image.size.height > 0 else {return}
    let ratio = min(bounds.width/image.size.width,bounds.height/image.size.height)*scale
    let width = image.size.width*ratio, height = image.size.height*ratio
    image.draw(in:CGRect(x:bounds.midX-width/2,y:bounds.midY-height/2,width:width,height:height),
      from:.zero,operation:.sourceOver,fraction:1)
  }
}

private struct SceneGradientBackground: View {
  @ObservedObject var media: NowPlaying
  let audio: SpectrumAnalyzer
  let item: SceneItem
  @State private var previousPalette = LiquidInk.fallback
  @State private var coverPalette = LiquidInk.fallback
  @State private var changedAt = Date.distantPast
  @State private var motionTime = 0.0
  @State private var lastFrame: Date?

  var body: some View {
    let custom = item.backgroundMode == "custom"
    let stops = custom ? (item.gradients["color"] ?? GradientSpec()).palette("#361870") : []
    let customPalette = stops.map {
      LiquidInk(NSColor(hex:$0.color)) ?? LiquidInk.fallback[0]
    }
    let coverage = stops.indices.map { index in
      let left = index == 0 ? 0 : (stops[index-1].offset + stops[index].offset)/2
      let right = index == stops.count-1 ? 1 : (stops[index].offset + stops[index+1].offset)/2
      return min(1.5,max(0.4,sqrt((right-left)*Double(stops.count))))
    }
    return TimelineView(.animation(minimumInterval:1.0/30)) { frame in
      let palette = custom ? customPalette : interpolatedPalette(at:frame.date)
      let pulse = audio.snapshot().onsetPulse(maximumAge:0.5)
      let brightness = item.coverBrightness/100
      if let image = LiquidInk.render(palette,time:motionTime,
                                      brightness:brightness,pulse:pulse,coverage:coverage) {
        Image(decorative:image,scale:1).resizable().interpolation(.high)
          .onChange(of: frame.date, initial: true) { _, date in
            if let lastFrame {
              let dt = min(0.1,max(0,date.timeIntervalSince(lastFrame)))
              motionTime += dt * item.gradientSpeed
            }
            lastFrame = date
          }
      }
    }.onReceive(media.$artwork) { image in
      guard !custom else{return}
      let next = image.flatMap(LiquidInk.extract) ?? LiquidInk.fallback
      guard next != coverPalette else{return}
      let now = Date()
      previousPalette = interpolatedPalette(at:now)
      coverPalette = next
      changedAt = now
    }
  }

  private func interpolatedPalette(at date:Date) -> [LiquidInk] {
    let fraction = min(1,max(0,date.timeIntervalSince(changedAt)/1.2))
    let blend = fraction*fraction*(3-2*fraction)
    return zip(previousPalette,coverPalette).map { $0.mixed(with:$1,amount:blend) }
  }
}

struct LiquidInk: Equatable {
  let r:Double
  let g:Double
  let b:Double

  init(_ r:Double,_ g:Double,_ b:Double) { self.r=r;self.g=g;self.b=b }

  init?(_ color:NSColor) {
    guard let rgb=color.usingColorSpace(.sRGB) else{return nil}
    self.init(rgb.redComponent,rgb.greenComponent,rgb.blueComponent)
  }

  static let fallback = [LiquidInk(0.08,0.13,0.31),LiquidInk(0.29,0.12,0.34),
                         LiquidInk(0.11,0.24,0.35),LiquidInk(0.04,0.07,0.16)]

  func mixed(with other:Self,amount:Double) -> Self {
    Self(r+(other.r-r)*amount,g+(other.g-g)*amount,b+(other.b-b)*amount)
  }

  private func distance(to other:Self) -> Double {
    let dr=r-other.r, dg=g-other.g, db=b-other.b
    return dr*dr+dg*dg+db*db
  }

  static func extract(_ image:NSImage) -> [Self]? {
    guard let source=image.cgImage(forProposedRect:nil,context:nil,hints:nil) else{return nil}
    let side=32
    var bytes=[UInt8](repeating:0,count:side*side*4)
    let drawn=bytes.withUnsafeMutableBytes { raw -> Bool in
      guard let context=CGContext(data:raw.baseAddress,width:side,height:side,bitsPerComponent:8,
                                   bytesPerRow:side*4,space:space,bitmapInfo:bitmapInfo.rawValue) else{return false}
      context.interpolationQuality = .medium
      context.draw(source,in:CGRect(x:0,y:0,width:side,height:side))
      return true
    }
    guard drawn else{return nil}
    var buckets:[Int:(count:Int,r:Int,g:Int,b:Int)]=[:]
    for index in stride(from:0,to:bytes.count,by:4) {
      let alpha=Int(bytes[index+3])
      guard alpha>=128 else{continue}
      let r=Int(bytes[index])*255/alpha, g=Int(bytes[index+1])*255/alpha, b=Int(bytes[index+2])*255/alpha
      let key=(r/32)*64+(g/32)*8+b/32
      let sample=buckets[key,default:(0,0,0,0)]
      buckets[key]=(sample.count+1,sample.r+r,sample.g+g,sample.b+b)
    }
    var candidates=buckets.sorted{$0.key<$1.key}.map { entry in
      let sample=entry.value, scale=255*Double(sample.count)
      return (ink:Self(Double(sample.r)/scale,Double(sample.g)/scale,Double(sample.b)/scale),
              weight:sqrt(Double(sample.count)))
    }
    guard let first=candidates.indices.max(by:{candidates[$0].weight<candidates[$1].weight}) else{return nil}
    var palette=[candidates.remove(at:first).ink]
    while palette.count<4 {
      let scores=candidates.map { candidate in
        let distance=palette.map{candidate.ink.distance(to:$0)}.min() ?? 0
        return candidate.weight * max(0,distance-0.018)
      }
      if let next=scores.indices.max(by:{scores[$0]<scores[$1]}),scores[next]>0 {
        palette.append(candidates.remove(at:next).ink)
      } else {
        let base=palette[0]
        let shade=[0.0,0.20,0.42,0.62][palette.count]
        let accent=base.r+base.g+base.b>0.9 ? Self(0.02,0.02,0.02) : Self(0.75,0.75,0.75)
        palette.append(base.mixed(with:accent,amount:shade))
      }
    }
    return palette
  }

  private static let space=CGColorSpace(name:CGColorSpace.sRGB)!
  private static let bitmapInfo=CGBitmapInfo(rawValue:CGImageAlphaInfo.premultipliedLast.rawValue).union(.byteOrder32Big)

  static func render(_ palette:[Self],time:Double,brightness:Double,pulse:Double=0,coverage:[Double]=[]) -> CGImage? {
    guard !palette.isEmpty else{return nil}
    let width=128, height=96
    let phase=time*0.22
    let beat=min(1,max(0,pulse))
    let saturation=1+0.18*beat
    let ground=palette[0]
    let blobs=(0..<max(7,palette.count)).map { index in
      let i=Double(index)
      let angle=phase*(0.75+i*0.13)+i*2.39996
      let spread=coverage.isEmpty ? 1 : coverage[(index+1)%coverage.count]
      let radius=(0.48+0.12*sin(angle*0.77))*spread
      return (x:0.5+cos(angle)*0.52,
              y:0.5+sin(angle*1.19)*0.49,
              inverseRadius:1/(radius*radius),ink:palette[(index+1)%palette.count])
    }
    var bytes=[UInt8](repeating:255,count:width*height*4)
    for y in 0..<height {
      let v=Double(y)/Double(height-1)
      for x in 0..<width {
        let u=Double(x)/Double(width-1)
        var r=ground.r*0.10,g=ground.g*0.10,b=ground.b*0.10,total=0.10
        for blob in blobs {
          let dx=u-blob.x, dy=v-blob.y
          let proximity=max(0,1-(dx*dx+dy*dy)*blob.inverseRadius)
          let weight=proximity*proximity
          r+=blob.ink.r*weight;g+=blob.ink.g*weight;b+=blob.ink.b*weight;total+=weight
        }
        let index=(y*width+x)*4
        let gain=255*min(1,max(0,brightness))*(1+0.10*beat)/total
        let luminance=0.2126*r+0.7152*g+0.0722*b
        bytes[index]=UInt8(min(255,max(0,(luminance+(r-luminance)*saturation)*gain)))
        bytes[index+1]=UInt8(min(255,max(0,(luminance+(g-luminance)*saturation)*gain)))
        bytes[index+2]=UInt8(min(255,max(0,(luminance+(b-luminance)*saturation)*gain)))
      }
    }
    guard let provider=CGDataProvider(data:Data(bytes) as CFData) else{return nil}
    return CGImage(width:width,height:height,bitsPerComponent:8,bitsPerPixel:32,
                   bytesPerRow:width*4,space:space,bitmapInfo:bitmapInfo,provider:provider,
                   decode:nil,shouldInterpolate:true,intent:.defaultIntent)
  }
}

enum LocalAvatar {
  static let root=FileManager.default.homeDirectoryForCurrentUser.appendingPathComponent(".wirepulse-avatar")
  static let page:URL = {
    if FileManager.default.fileExists(atPath:root.appendingPathComponent("import16.html").path),
       FileManager.default.fileExists(atPath:root.appendingPathComponent("import16.js").path){
      return root.appendingPathComponent("import16.html")
    }
    let candidate=root.appendingPathComponent("import15.html")
    let script=root.appendingPathComponent("import15.js")
    return FileManager.default.fileExists(atPath:candidate.path) && FileManager.default.fileExists(atPath:script.path)
      ? candidate : root.appendingPathComponent("import14.html")
  }()
  static var revision=0
  static var enabled:Bool {
    get{!UserDefaults.standard.bool(forKey:"avatarsDisabled")}
    set{UserDefaults.standard.set(!newValue,forKey:"avatarsDisabled");revision+=1}
  }
  static func selected(_ ext:String)->Bool {
    !UserDefaults.standard.bool(forKey:"avatarCleared."+ext) && FileManager.default.fileExists(atPath:source(ext).path)
  }
  static func clear(_ ext:String){
    guard ["glb","dat","ffsd"].contains(ext) else{return}
    UserDefaults.standard.removeObject(forKey:"avatarSource."+ext)
    // Remember deselection even for legacy files in the private folder.
    UserDefaults.standard.set(true,forKey:"avatarCleared."+ext)
    if ext=="glb"{UserDefaults.standard.set(false,forKey:"avatarPreferGLB12")}
    revision+=1
  }
  static func source(_ ext:String)->URL{
    if let url=UserDefaults.standard.url(forKey:"avatarSource."+ext){return url}
    return root.appendingPathComponent(ext=="glb" ? "body.glb" : ext=="dat" ? "resource.dat" : "character.ffsd")
  }
  static var model:URL{source("glb")}
  static func validate(_ url:URL,_ ext:String)throws{
    guard let size=try url.resourceValues(forKeys:[.fileSizeKey]).fileSize,(21...33554432).contains(size) else{throw CocoaError(.fileReadCorruptFile)}
    let file=try FileHandle(forReadingFrom:url)
    defer{try? file.close()}
    let data=try file.read(upToCount:96) ?? Data()
    var crc:UInt16=0
    for byte in data{
      crc ^= UInt16(byte)<<8
      for _ in 0..<8{crc = (crc<<1) ^ ((crc & 32768) != 0 ? 0x1021 : 0)}
    }
    let valid:Bool
    switch ext {
    case "dat":valid=size>64 && data.starts(with:"FFRA".utf8)
    case "ffsd":valid=size==96 && crc==0 && data.contains(where:{$0 != 0})
    default:valid=data.starts(with:[103,108,84,70,2,0,0,0]) && data.dropFirst(8).prefix(4).reversed().reduce(0){($0<<8)+Int($1)}==size
    }
    guard valid else{throw CocoaError(.fileReadCorruptFile)}
  }
  static func status(_ ext:String)->String? {
    guard !UserDefaults.standard.bool(forKey:"avatarCleared."+ext) else{return nil}
    let url=source(ext)
    guard FileManager.default.fileExists(atPath:url.path) else{
      return UserDefaults.standard.url(forKey:"avatarSource."+ext) == nil ? nil : "Archivo no disponible"
    }
    do{try validate(url,ext)}
    catch CocoaError.fileReadCorruptFile{return "Archivo no válido"}
    catch{return "Archivo no disponible"}
    switch ext{
    case "dat":return "Datos añadidos y verificados"
    case "ffsd":return "Personaje añadido y verificado"
    default:return "Modelo añadido y verificado"
    }
  }
  static func select(_ url:URL,_ ext:String)throws{
    try validate(url,ext)
    UserDefaults.standard.removeObject(forKey:"avatarCleared."+ext)
    UserDefaults.standard.set(url,forKey:"avatarSource."+ext)
    UserDefaults.standard.set(ext=="glb",forKey:"avatarPreferGLB12")
    revision+=1
  }
  static var useMii:Bool {
    guard selected("dat"),selected("ffsd"),!UserDefaults.standard.bool(forKey:"avatarPreferGLB12"),
     let count=try? source("dat").resourceValues(forKeys:[.fileSizeKey]).fileSize,
     (65...33554432).contains(count),
     (try? source("ffsd").resourceValues(forKeys:[.fileSizeKey]).fileSize)==96 else{return false}
    return ["module.js","rig.js"].allSatisfy{FileManager.default.fileExists(atPath:root.appendingPathComponent($0).path)}
  }
  static var ready:Bool {
    guard enabled,FileManager.default.fileExists(atPath:page.path),
      FileManager.default.fileExists(atPath:page.deletingPathExtension().appendingPathExtension("js").path) else{return false}
    if useMii{return true}
    guard selected("glb"),let size=try? model.resourceValues(forKeys:[.fileSizeKey]).fileSize,(21...33554432).contains(size),
      let file=try? FileHandle(forReadingFrom:model) else{return false}
    defer{try? file.close()}
    guard let header=try? file.read(upToCount:12),header.count==12 else{return false}
    return header.starts(with:[103,108,84,70,2,0,0,0]) && header.suffix(4).reversed().reduce(0){($0<<8)+Int($1)}==size
  }
  static func script()->String? {
    guard ready else{return nil}
    if useMii{
      guard let data=try? Data(contentsOf:source("dat")),data.starts(with:"FFRA".utf8),
       let character=try? Data(contentsOf:source("ffsd")),character.count==96 else{return nil}
      return "window.showBody('"+data.base64EncodedString()+"','"+character.base64EncodedString()+"')"
    }
    guard let modelData=try? Data(contentsOf:model) else{return nil}
    return "window.showBody('"+modelData.base64EncodedString()+"')"
  }
}
