import AppKit
import Combine
import SwiftUI
import UniformTypeIdentifiers

final class SceneEditorModel: ObservableObject {
  let original: Configuration, draft: Configuration, mediaConfiguration: Configuration, size: CGSize
  weak var window: NSWindow?
  @Published var timeState:SceneDocument?
  @Published var versions=[TimePulse]()
  @Published var timeIndex = -1
  @Published var timeBusy=false
  @Published var timeMotion=true
  weak var timeMesh:EditorMeshView?
  weak var timeViewport:EditorViewport?
  var originalThumbnail:Data?
  let originalScene:SceneDocument
  weak var selectionCanvas: EditorCanvasView?
  @Published var selected: String? {
    didSet {
      guard oldValue != selected, let canvas = selectionCanvas, canvas.window?.isVisible == true else { return }
      // Draw the overlay before SwiftUI lays out the new inspector.
      canvas.needsDisplay = true
      canvas.displayIfNeeded()
    }
  }
  @Published var snap: Bool
  @Published var inspector = true
  @Published var tutorial = false
  var tutorialSession=false
  func canAdd(_ kind:String)->Bool{(kind != "avatar" || LocalAvatar.ready) && (!tutorialSession || kind=="orb")}
  private var tutorialOrbs = Set<String>()
  var tutorialOrb:SceneItem?{document.items.last{tutorialOrbs.contains($0.id)}}
  var tutorialHasOrb:Bool{tutorialOrb != nil}
  @Published var tutorialPropertiesRequest=0
  func showTutorialProperties(){if let orb=tutorialOrb{selected=orb.id;inspector=true;tutorialPropertiesRequest+=1}}
  private struct EditingSnapshot: Equatable {
    let source: SceneDocument
    let destinations: [String:SceneDocument]
  }
  private var undo = [EditingSnapshot](), redo = [EditingSnapshot]()
  private var gestureBefore: EditingSnapshot?
  weak var globalSession: SceneEditorModel?
  private var transferTargets: [String:(name:String, profile:Configuration, draft:Configuration, baseline:SceneDocument)] = [:]
  struct TransferDisplay { let key:String; let name:String }
  private(set) var transferDisplays: [TransferDisplay] = []
  var hasTransfers: Bool{transferTargets.values.contains{$0.draft.scene != $0.baseline}}
  func setTransferTarget(_ key:String,screen:NSScreen,profile:Configuration) {
    let target=profile.preview()
    var scene=target.scene ?? SceneDocument.migrate(profile,screen.frame.size)
    scene.migrateMedia(path:profile.backgroundPath,dim:profile.n("dim"))
    target.scene=scene
    if scene.items.contains(where:{$0.mediaBackground}){target.backgroundPath=""}
    transferTargets[key]=(screen.localizedName,profile,target,scene)
    transferDisplays=transferTargets.map{TransferDisplay(key:$0.key,name:$0.value.name)}
      .sorted{$0.name.localizedStandardCompare($1.name) == .orderedAscending}
  }
  func restoreForDiscard() {
    var saved=original.scene ?? SceneDocument.migrate(original,size)
    saved.migrateMedia(path:original.backgroundPath,dim:original.n("dim"))
    document=saved
    for target in transferTargets.values {target.draft.scene=target.baseline}
  }
  func transferPreview(_ key:String)->Configuration?{transferTargets[key]?.draft}
  private func snapshot()->EditingSnapshot {
    EditingSnapshot(source:document,destinations:transferTargets.mapValues{$0.draft.scene!})
  }
  private func restore(_ previous:EditingSnapshot) {
    for (key,scene) in previous.destinations{transferTargets[key]?.draft.scene=scene}
    document=previous.source
    if item == nil{selected=nil}
  }
  func transferToDisplay(_ key:String,copy:Bool) {
    guard var item=item,!item.isBackground,!item.locked,let target=transferTargets[key],var destination=target.draft.scene else{return}
    guard destination.items.count<256 else{
      let alert=NSAlert()
      alert.messageText=L10n.text("El diseño admite como máximo 256 objetos")
      alert.runModal()
      return
    }
    checkpoint()
    let sourceID=item.id
    if copy || destination.items.contains(where:{$0.id==sourceID}){item.id=UUID().uuidString}
    destination.items.append(item)
    target.draft.scene=destination
    if !copy{document.items.removeAll{$0.id==sourceID};selected=nil}
  }
  func beginGesture(){if let globalSession{globalSession.beginGesture();return};if gestureBefore==nil{gestureBefore=snapshot()}}
  func endGesture(){if let globalSession{globalSession.endGesture();return};guard let before=gestureBefore else{return};gestureBefore=nil;if before != snapshot(){undo.append(before);if undo.count>80{undo.removeFirst()};redo=[]}}
  var document: SceneDocument {
    get { draft.scene! }
    set {
      draft.scene = newValue
      objectWillChange.send()
    }
  }
  var item: SceneItem? { document.items.first { $0.id == selected } }
  init(_ config: Configuration, _ size: CGSize, mediaConfiguration: Configuration? = nil, sharedDraft: Configuration? = nil) {
    original = config
    self.mediaConfiguration = mediaConfiguration ?? config
    draft = sharedDraft ?? config.preview()
    self.size = size
    snap = config.editorSnap
    var scene = draft.scene ?? SceneDocument.migrate(config, size)
    scene.migrateMedia(path:config.backgroundPath,dim:config.n("dim"))
    if !scene.items.contains(where: {$0.isBackground}), scene.items.count < 256 {
      var background = SceneDocument.make("background", config, size)
      background.visible = false
      scene.items.insert(background, at: 0)
    }
    originalScene=scene
    draft.scene = scene
    if scene.items.contains(where: { $0.mediaBackground }) {draft.backgroundPath = ""}
    selected = draft.scene?.items.first { $0.kind == "card" && $0.visible }?.id
  }
  func checkpoint() {
    if let globalSession{globalSession.checkpoint();return}
    endGesture()
    undo.append(snapshot())
    if undo.count > 80 { undo.removeFirst() }
    redo = []
  }
  func update(refreshInspector: Bool = true, _ change: (inout SceneItem) -> Void) {
    guard let i = document.items.firstIndex(where: { $0.id == selected }) else { return }
    var doc = document
    change(&doc.items[i])
    if refreshInspector {document = doc} else {draft.scene = doc}
  }
  func toggleVisibility(_ id:String) {
    guard let index=document.items.firstIndex(where:{$0.id==id}) else{return}
    endGesture()
    checkpoint()
    var next=document
    next.items[index].visible.toggle()
    document=next
  }
  func change(_ action: (inout SceneItem) -> Void) {
    if gestureBefore==nil && globalSession?.gestureBefore==nil{checkpoint()}
    update(action)
  }
  func history(_ backwards: Bool) {
    if let globalSession{globalSession.history(backwards);return}
    endGesture()
    if backwards {
      guard let doc = undo.popLast() else { return }
      redo.append(snapshot())
      restore(doc)
    } else {
      guard let doc = redo.popLast() else { return }
      undo.append(snapshot())
      restore(doc)
    }
  }
  func save() {
    endGesture()
    for target in transferTargets.values where target.draft.scene != target.baseline {
      target.profile.scene=target.draft.scene
      target.profile.backgroundPath=target.draft.backgroundPath
      TimePulse.record(target.profile,target.baseline,target.draft.scene,nil)
    }
    original.editorSnap = snap
    original.scene = document
    if document.items.contains(where: { $0.mediaBackground }) {original.backgroundPath = ""}
    if !tutorialSession {TimePulse.record(original,originalScene,document,originalThumbnail)}
  }
  func duplicate() {
    guard var item = item, !item.isBackground else { return }
    checkpoint()
    item.id = UUID().uuidString
    item.name += " · copia"
    item.x += 0.02
    item.y += 0.02
    item.locked = false
    document.items.append(item)
    selected = item.id
  }
  func reorder(_ source:String,_ target:String,_ before:Bool){
    var order=Array(document.items.reversed());guard let i=order.firstIndex(where:{$0.id==source}),!order[i].isBackground,source != target,order.contains(where:{$0.id==target}) else{return}
    let item=order.remove(at:i),destination=order.firstIndex(where:{$0.id==target})!;let index=destination+(before || order[destination].isBackground ? 0:1);order.insert(item,at:index);let items=Array(order.reversed());guard items != document.items else{return};checkpoint();document.items=items;selected=source
  }
  func delete() {
    guard let item = item, !item.isBackground, !item.locked else { return }
    checkpoint()
    document.items.removeAll { $0.id == item.id }
    selected = nil
  }
  func bringToFront(){guard let item=item,!item.isBackground else{return};checkpoint();document.items.removeAll{$0.id==item.id};document.items.append(item)}
  func sendToBack(){guard let item=item,!item.isBackground else{return};checkpoint();document.items.removeAll{$0.id==item.id};let index=document.items.prefix{$0.isBackground}.count;document.items.insert(item,at:index)}
  func copyDesktopImage() {
    guard let screen = window?.screen,
          let url = NSWorkspace.shared.desktopImageURL(for:screen) else {return}
    do {
      let image = try SceneAssets.importAsset(url,widget:false)
      change { $0.asset = image.path }
    } catch {NSAlert(error:L10n.error(error)).runModal()}
  }
  func chooseLayerMedia(video:Bool=false) {
    let panel = NSOpenPanel()
    panel.allowedContentTypes = video ? [.image,.movie] : [.image]
    defer { window?.makeKeyAndOrderFront(nil) }
    guard panel.runModal() == .OK, let url = panel.url else {return}
    do {
      let image = try SceneAssets.importAsset(url, widget: false, backgroundVideo: video)
      change { $0.asset = image.path }
    } catch {
      NSAlert(error:L10n.error(error)).runModal()
    }
  }
  func add(_ kind: String) {
    guard canAdd(kind) else{return}
    guard document.items.count < 256, SceneDocument.addableKinds.contains(where:{$0.0==kind}) else { return }
    var item = SceneDocument.make(kind, draft, size)
    if kind == "image" || kind == "widget" {
      let panel = NSOpenPanel()
      panel.title = L10n.text(kind == "image" ? "Añadir imagen o GIF" : "Añadir widget HTML")
      panel.prompt = "Añadir"
      defer { window?.makeKeyAndOrderFront(nil) }
      panel.canChooseDirectories = kind == "widget"
      panel.canChooseFiles = true
      panel.allowsMultipleSelection = false
      panel.allowedContentTypes = kind == "image" ? [.image] : [.html, .zip]
      guard panel.runModal() == .OK, let url = panel.url else { return }
      do {
        item.asset = try SceneAssets.importAsset(url, widget: kind == "widget").path
        item.name = url.deletingPathExtension().lastPathComponent
        if kind == "image", let image = NSImage(contentsOfFile: item.asset), image.size.width > 0 {
          let ratio = image.size.height / image.size.width
          item.height = item.width * size.width * ratio / size.height
        }
      } catch {
        NSAlert(error: L10n.error(error)).runModal()
        return
      }
    }
    checkpoint()
    if tutorial && kind == "orb"{tutorialOrbs.insert(item.id)}
    document.items.append(item)
    selected = item.id
  }
}
enum SceneAssets {
  static func widgetRoot(for source: URL) -> URL {
    let file=source.standardizedFileURL
    var candidate=file.deletingLastPathComponent()
    while candidate.path != "/" {
      let parent=candidate.deletingLastPathComponent()
      if parent.lastPathComponent == "assets" {
        let package=parent.deletingLastPathComponent().lastPathComponent
        if package.hasPrefix("layout-"),
           UUID(uuidString:String(package.dropFirst(7))) != nil {
          return candidate
        }
      }
      if parent.lastPathComponent == "Assets",
         parent.deletingLastPathComponent().lastPathComponent == "WirePulse",
         UUID(uuidString:candidate.lastPathComponent) != nil {
        return candidate
      }
      candidate=parent
    }
    return file.deletingLastPathComponent()
  }

  static func importAsset(_ source: URL, widget: Bool, backgroundVideo: Bool = false) throws -> URL {
    let fm = FileManager.default
    let folder = fm.urls(for: .applicationSupportDirectory, in: .userDomainMask)[0]
      .appendingPathComponent("WirePulse/Assets/" + UUID().uuidString, isDirectory: true)
    try fm.createDirectory(at: folder, withIntermediateDirectories: true)
    do {
      let attrs = try fm.attributesOfItem(atPath: source.path)
      if attrs[.type] as? FileAttributeType == .typeDirectory {
        try validate(source)
        let dest = folder.appendingPathComponent("widget")
        try fm.copyItem(at: source, to: dest)
        return try entry(dest)
      }
      if source.pathExtension.lowercased() == "zip" {
        try extractZip(source,to:folder)
        return try entry(folder)
      }
      let isBackgroundVideo = backgroundVideo && BackgroundMedia.isVideo(source)
      guard isBackgroundVideo || ((attrs[.size] as? NSNumber)?.intValue ?? 0) <= 128 * 1024 * 1024 else {
        throw failure("El archivo es demasiado grande.")
      }
      let dest = folder.appendingPathComponent(source.lastPathComponent)
      try fm.copyItem(at: source, to: dest)
      return dest
    } catch {
      try? fm.removeItem(at: folder)
      throw error
    }
  }
  static func validateZip(_ source:URL,limit:Int) throws {_ = try zipEntries(source,limit:limit)}
  private static func zipEntries(_ source: URL,limit:Int) throws -> [String] {
    let size=try source.resourceValues(forKeys:[.fileSizeKey]).fileSize ?? 0
    guard size<=limit else{throw failure("ZIP demasiado grande o incompleto.")}
    let data = try Data(contentsOf: source, options: .mappedIfSafe)
    guard data.count <= limit, data.count >= 22 else {
      throw failure("ZIP demasiado grande o incompleto.")
    }
    func u16(_ i: Int) -> Int { Int(data[i]) | Int(data[i + 1]) << 8 }
    func u32(_ i: Int) -> Int { u16(i) | u16(i + 2) << 16 }
    guard
      let end = stride(from: data.count - 22, through: max(0, data.count - 65557), by: -1).first(
        where: { u32($0) == 0x0605_4b50 })
    else { throw failure("ZIP no compatible.") }
    let count = u16(end + 10)
    var cursor = u32(end + 16)
    var total = 0;var names=Set<String>();var paths=[String]()
    guard count > 0, count <= 2048 else { throw failure("Demasiados archivos.") }
    for _ in 0..<count {
      guard cursor >= 0, cursor + 46 <= data.count, u32(cursor) == 0x0201_4b50 else {
        throw failure("Índice ZIP no válido.")
      }
      let length = u16(cursor + 28)
      let extra = u16(cursor + 30)
      let comment = u16(cursor + 32)
      let attributes = u32(cursor + 38)
      guard cursor + 46 + length + extra + comment <= data.count,
        let name = String(
          data: data.subdata(in: (cursor + 46)..<(cursor + 46 + length)), encoding: .utf8),
        !name.hasPrefix("/"), !name.contains("\\"), !name.contains("\0"), !name.contains(":"),names.insert(name.lowercased()).inserted,
        !name.isEmpty,!name.split(separator: "/").contains(where:{$0==".." || $0=="."}), (attributes >> 16) & 0xf000 != 0xa000
      else { throw failure("El ZIP contiene enlaces o rutas no válidas.") }
      if u32(cursor+24)>16777216 && u32(cursor+20)<u32(cursor+24)/500 {throw failure("Compresión excesiva.")}
      total += u32(cursor + 24)
      guard total <= limit else {
        throw failure("El contenido del ZIP es demasiado grande.")
      }
      paths.append(name)
      cursor += 46 + length + extra + comment
    }
    return paths
  }
  static func extractZip(_ source:URL,to folder:URL,limit:Int=128*1024*1024) throws {
    let entries=try zipEntries(source,limit:limit)
    let fm=FileManager.default
    try fm.createDirectory(at:folder,withIntermediateDirectories:true)
    var remaining=limit
    for name in entries {
      let target=folder.appendingPathComponent(name)
      if name.hasSuffix("/"){
        try fm.createDirectory(at:target,withIntermediateDirectories:true)
        continue
      }
      try fm.createDirectory(at:target.deletingLastPathComponent(),withIntermediateDirectories:true)
      guard !fm.fileExists(atPath:target.path),fm.createFile(atPath:target.path,contents:nil) else{throw failure("Ruta duplicada en el ZIP.")}
      let glob=name.reduce(into:""){if "[?*".contains($1){$0.append("\\")};$0.append($1)}
      let reader=Process(),pipe=Pipe()
      reader.executableURL=URL(fileURLWithPath:"/usr/bin/unzip")
      reader.arguments=["-p",source.path,glob]
      reader.standardOutput=pipe;reader.standardError=FileHandle.nullDevice
      let output=try FileHandle(forWritingTo:target)
      defer{try? output.close()}
      try reader.run()
      defer{if reader.isRunning{reader.terminate();reader.waitUntilExit()}}
      let input=pipe.fileHandleForReading
      defer{try? input.close()}
      while let chunk=try input.read(upToCount:65536),!chunk.isEmpty{
        guard chunk.count<=remaining else{throw failure("El contenido del ZIP es demasiado grande.")}
        if name=="layout.json",try output.offset()+UInt64(chunk.count)>2*1024*1024{throw failure("Manifiesto demasiado grande.")}
        remaining-=chunk.count
        try output.write(contentsOf:chunk)
      }
      reader.waitUntilExit()
      guard reader.terminationStatus==0 else{throw failure("No se pudo abrir el ZIP.")}
    }
  }
  static func failure(_ text: String) -> NSError {
    NSError(domain: "WirePulse", code: 1, userInfo: [NSLocalizedDescriptionKey: text])
  }
  static func validate(_ folder: URL,limit:Int=128*1024*1024) throws {
    let fm = FileManager.default
    guard
      let files = fm.enumerator(
        at: folder, includingPropertiesForKeys: [.isSymbolicLinkKey, .fileSizeKey])
    else { throw failure("No se puede leer la carpeta.") }
    var count = 0
    var total = 0
    for case let url as URL in files {
      let values = try url.resourceValues(forKeys: [.isSymbolicLinkKey, .fileSizeKey])
      count += 1
      total += values.fileSize ?? 0
      if values.isSymbolicLink == true || count > 2048 || total > limit {
        throw failure("Paquete demasiado grande o con enlaces no compatibles.")
      }
    }
  }
  static func entry(_ folder: URL) throws -> URL {
    let files =
      (FileManager.default.enumerator(at: folder, includingPropertiesForKeys: nil)?.allObjects
      as? [URL] ?? []).filter { ["html", "htm"].contains($0.pathExtension.lowercased()) }.sorted {
        a, b in
        if (a.lastPathComponent == "index.html") != (b.lastPathComponent == "index.html") {
          return a.lastPathComponent == "index.html"
        }
        return a.path.count == b.path.count ? a.path < b.path : a.path.count < b.path.count
      }
    guard let first = files.first else { throw failure("El widget necesita index.html.") }
    return first
  }
}
final class EditorCanvasView: NSView {
  override var isFlipped: Bool { true }
  override var acceptsFirstResponder: Bool { true }
  let model: SceneEditorModel
  private(set) var desktopSize: CGSize
  private var desktopBounds: CGRect {CGRect(origin:.zero,size:desktopSize)}

  func updateViewport(desktop size:CGSize,visible:CGRect) {
    desktopSize=size
    frame=visible
    bounds=CGRect(x:visible.minX,y:size.height-visible.maxY,width:visible.width,height:visible.height)
    needsDisplay=true
  }
  var start = CGPoint.zero, initial = CGRect.zero, handle = -1, dragging = false
  private var initialRotation = 0.0
  private var pointerPanPoint: CGPoint?
  private var touchPanPoint: CGPoint?
  private enum TrackpadIntent: String { case zoom, rotation, move }
  private var trackpadIntent: TrackpadIntent?
  private var inTrackpadGesture = false
  private var gestureTimeout: Timer?
  private var zoomEvidence: CGFloat = 0
  private var rotationEvidence: CGFloat = 0
  private var trackpadRotation: (id: String, start: Double, angle: Double)?
  private var feedback = EditorHaptics()
  private var exclusiveID:String?
  private var pinchResizing=false
  private var trackpadMove: (id:String, initial:CGRect, unsnapped:CGRect)?
  private var exclusiveItem:SceneItem? {
    guard let item=model.item,item.id==exclusiveID,item.visible,!item.locked,!item.isBackground else{return nil}
    return item
  }
  private func resizeExclusive(by factor:CGFloat)->Bool {
    guard let item=exclusiveItem else{return false}
    guard factor.isFinite,factor>0 else{return true}
    let rect=item.rect(desktopSize)
    guard rect.width>0,rect.height>0 else{return true}
    let minimum=min(1,16/min(rect.width,rect.height))
    let maximum=max(1,min(2*desktopSize.width/rect.width,2*desktopSize.height/rect.height))
    let scale=min(maximum,max(minimum,factor))
    guard abs(scale-1)>0.0001 else{return true}
    let width=rect.width*scale,height=rect.height*scale
    let resized=CGRect(x:rect.midX-width/2,y:rect.midY-height/2,width:width,height:height)
    if pinchResizing { model.update(refreshInspector:false){$0.setRect(resized,desktopSize)} }
    else { model.change{$0.setRect(resized,desktopSize)} }
    needsDisplay=true
    return true
  }
  private func endPinchResize() {
    guard pinchResizing else{return}
    pinchResizing=false
    model.endGesture()
    DispatchQueue.main.async{[weak model] in model?.objectWillChange.send()}
  }
  weak var viewport: EditorViewport?
  var finishSession: ((Bool) -> Void)?
  private var verticalGuide:CGFloat?, horizontalGuide:CGFloat?
  init(_ model: SceneEditorModel, size: CGSize? = nil) {
    self.model = model
    desktopSize=size ?? model.size
    super.init(frame: CGRect(origin: .zero, size: size ?? model.size))
    allowedTouchTypes = [.direct]
  }
  required init?(coder: NSCoder) { fatalError() }
  static func handles(_ r: CGRect) -> [CGPoint] {
    [
      CGPoint(x: r.minX, y: r.minY), CGPoint(x: r.midX, y: r.minY), CGPoint(x: r.maxX, y: r.minY),
      CGPoint(x: r.maxX, y: r.midY), CGPoint(x: r.maxX, y: r.maxY), CGPoint(x: r.midX, y: r.maxY),
      CGPoint(x: r.minX, y: r.maxY), CGPoint(x: r.minX, y: r.midY),
    ]
  }
  private func rotationHandle(_ rect: CGRect, _ angle: Double) -> CGPoint {
    Self.rotate(CGPoint(x:rect.midX,y:rect.minY-25),CGPoint(x:rect.midX,y:rect.midY),angle)
  }
  override func draw(_ dirtyRect: NSRect) {
    if verticalGuide != nil || horizontalGuide != nil {
      NSColor.systemCyan.setStroke()
      let guides=NSBezierPath()
      guides.lineWidth=1
      if let x=verticalGuide {
        guides.move(to:CGPoint(x:x,y:bounds.minY))
        guides.line(to:CGPoint(x:x,y:bounds.maxY))
      }
      if let y=horizontalGuide {
        guides.move(to:CGPoint(x:bounds.minX,y:y))
        guides.line(to:CGPoint(x:bounds.maxX,y:y))
      }
      guides.stroke()
    }
    for object in model.document.items where object.visible && object.id != model.selected && !object.isBackground {
      let outline = outlinePath(object.rect(desktopSize), object.rotation)
      guard outline.bounds.insetBy(dx: -1, dy: -1).intersects(dirtyRect) else { continue }
      NSColor.lightGray.withAlphaComponent(0.6).setStroke()
      outline.setLineDash([4,3],count:2,phase:0)
      outline.stroke()
    }
    guard let item = model.item, item.visible else { return }
    let r = item.rect(desktopSize)
    let color = item.locked || exclusiveItem != nil ? NSColor.systemOrange : NSColor.systemCyan
    color.setStroke()
    let outline = outlinePath(r, model.item?.rotation ?? 0)
    outline.lineWidth = 2
    outline.stroke()
    if !item.locked && !item.isBackground {
      let knob = rotationHandle(r,item.rotation)
      color.setFill()
      NSBezierPath(ovalIn:CGRect(x:knob.x-5,y:knob.y-5,width:10,height:10)).fill()
      for p in Self.handles(r).map({ Self.rotate($0, CGPoint(x: r.midX, y: r.midY), item.rotation) }
      ) {
        NSColor.white.setFill()
        NSBezierPath(rect: CGRect(x: p.x - 4, y: p.y - 4, width: 8, height: 8)).fill()
      }
    }
  }
  static func rotate(_ p: CGPoint, _ c: CGPoint, _ degrees: Double) -> CGPoint {
    let a = degrees * Double.pi / 180
    let co = cos(a)
    let si = sin(a)
    let x = Double(p.x - c.x)
    let y = Double(p.y - c.y)
    return CGPoint(x: Double(c.x) + x * co - y * si, y: Double(c.y) + x * si + y * co)
  }
  func outlinePath(_ r: CGRect, _ angle: Double) -> NSBezierPath {
    let p = NSBezierPath()
    let corners = [
      CGPoint(x: r.minX, y: r.minY), CGPoint(x: r.maxX, y: r.minY), CGPoint(x: r.maxX, y: r.maxY),
      CGPoint(x: r.minX, y: r.maxY),
    ].map { Self.rotate($0, CGPoint(x: r.midX, y: r.midY), angle) }
    p.move(to: corners[0])
    for c in corners.dropFirst() { p.line(to: c) }
    p.close()
    return p
  }
  override func updateTrackingAreas() {
    for area in trackingAreas { removeTrackingArea(area) }
    addTrackingArea(NSTrackingArea(rect:.zero, options:[.activeInKeyWindow,.inVisibleRect,.cursorUpdate,.mouseMoved], owner:self,userInfo:nil))
    super.updateTrackingAreas()
  }

  private func object(at point: CGPoint, includingLocked: Bool = false) -> SceneItem? {
    model.document.items.last {
      guard $0.visible, includingLocked || !$0.locked, !$0.isBackground else { return false }
      let rect = $0.rect(desktopSize)
      if $0.rotation == 0 { return rect.contains(point) }
      return rect.contains(Self.rotate(point,CGPoint(x:rect.midX,y:rect.midY),-$0.rotation))
    }
  }

  private func cursor(at point: CGPoint) -> NSCursor {
    if dragging { return handle == -1 ? .closedHand : .crosshair }
    if let item = model.item, item.visible, !item.locked, !item.isBackground {
      let rect = item.rect(desktopSize)
      let center = CGPoint(x:rect.midX,y:rect.midY)
      let knob = rotationHandle(rect,item.rotation)
      if hypot(knob.x-point.x,knob.y-point.y)<11 { return .crosshair }
      if let index = Self.handles(rect).firstIndex(where:{
        let handle=Self.rotate($0,center,item.rotation)
        return hypot(handle.x-point.x,handle.y-point.y)<11
      }) {
        if item.rotation == 0 {
          if index == 1 || index == 5 { return .resizeUpDown }
          if index == 3 || index == 7 { return .resizeLeftRight }
        }
        return .crosshair
      }
    }
    return object(at:point) == nil ? .arrow : .openHand
  }

  override func cursorUpdate(with event: NSEvent) { cursor(at:convert(event.locationInWindow,from:nil)).set() }
  override func mouseMoved(with event: NSEvent) { cursorUpdate(with:event) }

  override func touchesBegan(with event: NSEvent) {
    touchPanPoint = nil
    guard !dragging, let touch = singleDirectTouch(in: event),
          object(at: touch.location(in: self), includingLocked: true) == nil else { return }
    touchPanPoint = touch.location(in: nil)
  }

  override func touchesMoved(with event: NSEvent) {
    guard let previous = touchPanPoint, let touch = singleDirectTouch(in: event) else {
      touchPanPoint = nil
      return
    }
    let current = touch.location(in: nil)
    viewport?.pan(byWindowDelta: CGVector(dx: current.x - previous.x, dy: current.y - previous.y))
    touchPanPoint = current
  }

  override func touchesEnded(with event: NSEvent) { touchPanPoint = nil }
  override func touchesCancelled(with event: NSEvent) { touchPanPoint = nil }

  private func singleDirectTouch(in event: NSEvent) -> NSTouch? {
    let touches = event.touches(matching: .touching, in: self)
    guard touches.count == 1, let touch = touches.first, touch.type == .direct else { return nil }
    return touch
  }

  override func beginGesture(with event: NSEvent) {
    touchPanPoint = nil
    finishTrackpadGesture()
    inTrackpadGesture=true
  }

  private func accepts(_ intent: TrackpadIntent, phase: NSEvent.Phase, ready: Bool)->Bool {
    if phase.contains(.cancelled) {
      if trackpadIntent==intent {finishTrackpadGesture(cancel:true)}
      return false
    }
    if !inTrackpadGesture {
      gestureTimeout?.invalidate()
      // Some Sidecar streams omit the enclosing begin/end events.
      let timer=Timer(timeInterval:0.25,repeats:false){[weak self] _ in self?.finishTrackpadGesture()}
      gestureTimeout=timer
      RunLoop.main.add(timer,forMode:.common)
    }
    if let trackpadIntent{return trackpadIntent==intent}
    guard ready,!phase.contains(.ended) else{return false}
    trackpadIntent=intent
    RecoverySession.append("Editor gesture: "+intent.rawValue)
    return true
  }

  private func finishTrackpadGesture(cancel:Bool=false) {
    gestureTimeout?.invalidate()
    gestureTimeout=nil
    inTrackpadGesture=false
    trackpadIntent=nil
    zoomEvidence=0
    rotationEvidence=0
    endTrackpadRotation(cancel:cancel)
    endPinchResize()
    endTrackpadMove(cancel:cancel)
  }

  override func magnify(with event: NSEvent) {
    let delta=event.magnification
    guard !dragging,delta.isFinite else{return}
    if trackpadIntent == nil {zoomEvidence+=delta}
    let first=trackpadIntent == nil
    guard accepts(.zoom,phase:event.phase,ready:abs(zoomEvidence)>=0.007) else{return}
    let amount=first ? zoomEvidence : delta
    guard amount != 0 else{return}
    if exclusiveItem != nil {
      if !pinchResizing {model.beginGesture();pinchResizing=true}
      _=resizeExclusive(by:1 + amount)
      return
    }
    viewport?.magnify(by:1 + amount,at:event.locationInWindow)
  }

  override func scrollWheel(with event: NSEvent) {
    guard !dragging,event.scrollingDeltaX.isFinite,event.scrollingDeltaY.isFinite else { return }
    if event.modifierFlags.contains(.control),exclusiveItem != nil {
      guard event.momentumPhase.isEmpty,event.scrollingDeltaY != 0 else{return}
      let sensitivity:CGFloat=event.hasPreciseScrollingDeltas ? 0.012 : 0.12
      _=resizeExclusive(by:exp(event.scrollingDeltaY*sensitivity))
      return
    }
    if event.hasPreciseScrollingDeltas, exclusiveItem != nil {
      moveExclusive(with:event)
      return
    }
    viewport?.scroll(with:event)
  }

  private func moveExclusive(with event:NSEvent) {
    // Momentum belongs to viewport scrolling. Objects stop when the fingers lift.
    guard event.momentumPhase.isEmpty else{return}
    if event.phase.contains(.began), trackpadIntent == .move { finishTrackpadGesture() }
    defer {
      if trackpadIntent == .move && event.phase.contains(.ended) {finishTrackpadGesture()}
    }
    let dx=event.scrollingDeltaX,dy=event.scrollingDeltaY
    guard dx.isFinite,dy.isFinite,
          accepts(.move,phase:event.phase,ready:dx != 0 || dy != 0),
          let item=exclusiveItem else{return}
    if let current=trackpadMove,current.id != item.id {finishTrackpadGesture();return}
    guard dx != 0 || dy != 0 else{return}
    let size=desktopSize
    guard size.width>0,size.height>0 else{return}
    if trackpadMove == nil {
      let rect=item.rect(size)
      model.beginGesture()
      feedback.clear()
      trackpadMove=(item.id,rect,rect)
    }
    guard var movement=trackpadMove else{return}
    let scale=viewport?.documentPointsPerViewPoint ?? 1
    movement.unsnapped=clampedMove(movement.unsnapped.offsetBy(dx:dx*scale,dy:dy*scale))
    trackpadMove=movement
    let rect=magneticMove(movement.unsnapped,item:item,modifiers:event.modifierFlags)
    updateGuideFeedback()
    model.update(refreshInspector:false){$0.setRect(rect,size)}
    needsDisplay=true
  }

  private func endTrackpadMove(cancel:Bool) {
    guard let move=trackpadMove else{return}
    trackpadMove=nil
    verticalGuide=nil
    horizontalGuide=nil
    feedback.clear()
    needsDisplay=true
    if cancel,model.item?.id==move.id {
      model.update(refreshInspector:false){$0.setRect(move.initial,desktopSize)}
      needsDisplay=true
    }
    model.endGesture()
  }

  private func setRotation(_ rawAngle: Double, modifiers: NSEvent.ModifierFlags) {
    guard rawAngle.isFinite else{return}
    var angle=rawAngle.truncatingRemainder(dividingBy:360)
    if angle>180 { angle-=360 }
    if angle < -180 { angle+=360 }
    let snapped=(angle/15).rounded()*15
    if model.snap && !modifiers.contains(.option) && abs(angle-snapped)<=4 {
      angle=snapped
      feedback.track([.value(snapped)])
    } else { feedback.clear() }
    model.update(refreshInspector:trackpadRotation == nil) { $0.rotation=angle }
    needsDisplay=true
  }

  override func rotate(with event: NSEvent) {
    let delta=CGFloat(event.rotation)
    guard !dragging,delta.isFinite else{return}
    if trackpadIntent == nil {
      guard let item=model.item,item.visible,!item.isBackground,!item.locked,item.rotation.isFinite else{return}
      rotationEvidence+=delta
    }
    let first=trackpadIntent == nil
    guard accepts(.rotation,phase:event.phase,ready:abs(rotationEvidence)>=0.7) else{return}
    if trackpadRotation == nil, let item=model.item,
       item.visible, !item.isBackground, !item.locked, item.rotation.isFinite {
      model.beginGesture()
      feedback.clear()
      trackpadRotation=(item.id,item.rotation,item.rotation)
    }
    guard var rotation=trackpadRotation else{return}
    guard model.item?.id == rotation.id else {
      endTrackpadRotation()
      return
    }
    rotation.angle-=Double(first ? rotationEvidence : delta)
    guard rotation.angle.isFinite else{return}
    trackpadRotation=rotation
    setRotation(rotation.angle,modifiers:event.modifierFlags)
  }

  private func endTrackpadRotation(cancel: Bool = false) {
    guard let rotation=trackpadRotation else { return }
    if cancel, model.item?.id == rotation.id { model.update(refreshInspector:false) { $0.rotation=rotation.start } }
    trackpadRotation=nil
    model.endGesture()
    feedback.clear()
    // The draft drives rendering. Keep the SwiftUI inspector out of the
    // window-server gesture transaction; the next inspector interaction refreshes it.
  }

  override func endGesture(with event: NSEvent) {
    finishTrackpadGesture(cancel:event.phase.contains(.cancelled))
  }

  override func menu(for event: NSEvent) -> NSMenu? {
    window?.makeFirstResponder(self)
    let hit=object(at:convert(event.locationInWindow,from:nil),includingLocked:true)
    if let hit { model.selected=hit.id }
    let menu=NSMenu()
    func add(_ title:String,_ action:Selector,_ shortcut:String = "") {
      let item=NSMenuItem(title:title,action:action,keyEquivalent:shortcut)
      item.target=self
      menu.addItem(item)
    }
    if let hit {
      if !hit.locked {
        add(L10n.text("Duplicar"),#selector(duplicateSelection),"d")
        add(L10n.text("Eliminar objeto"),#selector(deleteSelection))
        menu.addItem(.separator())
      }
    }
    let spanish=L10n.language=="es"
    add(spanish ? "Acercar" : "Zoom In",#selector(zoomIn),"+")
    add(spanish ? "Alejar" : "Zoom Out",#selector(zoomOut),"-")
    add(spanish ? "Tamaño real" : "Actual Size",#selector(actualSize),"0")
    return menu
  }

  @objc private func duplicateSelection(){model.duplicate()}
  @objc private func deleteSelection(){model.delete()}
  @objc private func zoomIn(){viewport?.magnify(by:1.25)}
  @objc private func zoomOut(){viewport?.magnify(by:0.8)}
  @objc private func actualSize(){viewport?.resetZoom()}

  override func mouseDown(with event: NSEvent) {
    finishTrackpadGesture()
    pointerPanPoint = nil
    window?.makeFirstResponder(self)
    feedback.clear()
    let p = convert(event.locationInWindow, from: nil)
    if event.clickCount==2,let hit=object(at:p) {
      let leave=exclusiveID==hit.id
      model.selected=hit.id
      exclusiveID=leave ? nil : hit.id
      needsDisplay=true
      return
    }
    handle = -1
    if let item = model.item, !item.locked, !item.isBackground {
      let rect = item.rect(desktopSize)
      let center = CGPoint(x: rect.midX, y: rect.midY)
      let local = Self.rotate(p, center, -item.rotation)
      handle = Self.handles(rect).firstIndex { hypot($0.x-local.x, $0.y-local.y) < 11 } ?? -1
      if hypot(rect.midX-local.x, rect.minY-25-local.y) < 11 { handle = 8 }
    }
    if handle < 0 {
      let selected=object(at:p)?.id
      if exclusiveItem != nil && selected != exclusiveID {return}
      if model.selected != selected { model.selected = selected;exclusiveID=nil }
      if selected == nil, object(at: p, includingLocked: true) == nil {
        pointerPanPoint = event.locationInWindow
      }
    }
    guard let item = model.item, !item.locked, !item.isBackground else {
      needsDisplay = true
      return
    }
    start = p
    initial = item.rect(desktopSize)
    initialRotation = item.rotation
    dragging = true
    model.beginGesture()
    cursor(at:p).set()
    needsDisplay = true
  }
  override func mouseDragged(with event: NSEvent) {
    if let previous = pointerPanPoint {
      let current = event.locationInWindow
      viewport?.pan(byWindowDelta: CGVector(dx: current.x - previous.x, dy: current.y - previous.y))
      pointerPanPoint = current
      return
    }

    guard dragging, let item = model.item, !item.isBackground else { return }
    let p = convert(event.locationInWindow, from: nil)
    let dx = p.x - start.x
    let dy = p.y - start.y
    if handle == 8 {
      let from = atan2(Double(start.y-initial.midY),Double(start.x-initial.midX))
      let to = atan2(Double(p.y-initial.midY),Double(p.x-initial.midX))
      setRotation(initialRotation+(to-from)*180/Double.pi,modifiers:event.modifierFlags)
      return
    }
    verticalGuide=nil;horizontalGuide=nil
    var r = initial
    if handle < 0 {
      r.origin.x += dx
      r.origin.y += dy
      r=magneticMove(r,item:item,modifiers:event.modifierFlags)
    } else {
      let local = Self.rotate(CGPoint(x: dx, y: dy), .zero, -item.rotation)
      let dx = local.x
      let dy = local.y
      var left = initial.minX
      var top = initial.minY
      var right = initial.maxX
      var bottom = initial.maxY
      if [0, 6, 7].contains(handle) { left += dx }
      if [2, 3, 4].contains(handle) { right += dx }
      if [0, 1, 2].contains(handle) { top += dy }
      if [4, 5, 6].contains(handle) { bottom += dy }
      var w = max(16, right - left)
      var h = max(16, bottom - top)
      if item.keepAspect && !event.modifierFlags.contains(.option) {
        let ratio = initial.width / initial.height
        if abs(dx / initial.width) > abs(dy / initial.height) {
          h = w / ratio
        } else {
          w = h * ratio
        }
        if [0, 6, 7].contains(handle) { left = initial.maxX - w }
        if [0, 1, 2].contains(handle) { top = initial.maxY - h }
      }
      r = CGRect(x: left, y: top, width: w, height: h)
      let old = Self.rotate(
        Self.handles(initial)[(handle + 4) % 8], CGPoint(x: initial.midX, y: initial.midY),
        item.rotation)
      let new = Self.rotate(
        Self.handles(r)[(handle + 4) % 8], CGPoint(x: r.midX, y: r.midY), item.rotation)
      r.origin.x += old.x - new.x
      r.origin.y += old.y - new.y
    }
    updateGuideFeedback()
    model.update { $0.setRect(r, desktopSize) }
    needsDisplay = true
  }
  private func clampedMove(_ rect:CGRect)->CGRect {
    let keepX=min(12,rect.width/2,bounds.width/2)
    let keepY=min(12,rect.height/2,bounds.height/2)
    return CGRect(x:max(bounds.minX+keepX-rect.width,min(bounds.maxX-keepX,rect.minX)),
           y:max(bounds.minY+keepY-rect.height,min(bounds.maxY-keepY,rect.minY)),
           width:rect.width,height:rect.height)
  }

  private func magneticMove(_ rect:CGRect,item:SceneItem,modifiers:NSEvent.ModifierFlags)->CGRect {
    verticalGuide=nil
    horizontalGuide=nil
    var adjusted=rect
    if model.snap && !modifiers.contains(.option) {
      let others=model.document.items.filter{$0.id != item.id && $0.visible}.map{$0.rect(desktopSize)}
      var xs=[CGFloat(0),desktopBounds.midX,desktopBounds.maxX]+others.flatMap{[$0.minX,$0.midX,$0.maxX]}
      var ys=[CGFloat(0),desktopBounds.midY,desktopBounds.maxY]+others.flatMap{[$0.minY,$0.midY,$0.maxY]}
      if let display=window?.screen {
        let f=display.frame
        let editor=(window as? SceneEditorWindow) ?? NSApp.windows.compactMap{$0 as? SceneEditorWindow}.first
        let work=editor?.workArea(display) ?? display.visibleFrame
        if !work.isEmpty && !f.isEmpty {
          let sx=desktopSize.width/f.width,sy=desktopSize.height/f.height
          xs += [(work.minX-f.minX)*sx,(work.maxX-f.minX)*sx]
          ys += [(f.maxY-work.maxY)*sy,(f.maxY-work.minY)*sy]
        }
      }
      let x=nearestGuide([rect.minX,rect.midX,rect.maxX],xs)
      let y=nearestGuide([rect.minY,rect.midY,rect.maxY],ys)
      adjusted=rect.offsetBy(dx:x.offset,dy:y.offset)
      verticalGuide=x.target
      horizontalGuide=y.target
    }
    let clamped=clampedMove(adjusted)
    if clamped.minX != adjusted.minX {verticalGuide=nil}
    if clamped.minY != adjusted.minY {horizontalGuide=nil}
    return clamped
  }

  private func updateGuideFeedback() {
    var targets=[EditorHaptics.Target]()
    if let x=verticalGuide { targets.append(.vertical(Double(x))) }
    if let y=horizontalGuide { targets.append(.horizontal(Double(y))) }
    feedback.track(targets)
  }

  func nearest(_ edges: [CGFloat], _ targets: [CGFloat]) -> CGFloat {
    nearestGuide(edges,targets).offset
  }
  func nearestGuide(_ edges:[CGFloat],_ targets:[CGFloat])->(offset:CGFloat,target:CGFloat?) {
    var match:(offset:CGFloat,target:CGFloat?)=(0,nil)
    var best: CGFloat = 8
    for t in targets {
      for e in edges where abs(t - e) < best {
        best = abs(t - e)
        match = (t-e,t)
      }
    }
    return match
  }
  override func mouseUp(with event: NSEvent) {
    pointerPanPoint = nil
    dragging=false
    model.endGesture()
    feedback.clear()
    cursorUpdate(with:event)
    verticalGuide=nil;horizontalGuide=nil
    needsDisplay=true
  }
  override func keyDown(with event: NSEvent) {
    if event.modifierFlags.contains(.command) {
      switch event.charactersIgnoringModifiers {
      case "z": model.history(!event.modifierFlags.contains(.shift))
      case "d": model.duplicate()
      case "s": finishSession?(true)
      case "+", "=": zoomIn()
      case "-": zoomOut()
      case "0": actualSize()
      default: super.keyDown(with: event)
      }
    } else if event.keyCode == 53 {
      if exclusiveID != nil {exclusiveID=nil;endPinchResize()}
      else {finishSession?(false)}
    } else if event.keyCode == 51 || event.keyCode == 117 {
      model.delete()
    } else {
      super.keyDown(with: event)
    }
    needsDisplay = true
  }
}
private struct EditorHitAreas: PreferenceKey {
  static let defaultValue: [CGRect] = []
  static func reduce(value: inout [CGRect], nextValue: () -> [CGRect]) {
    value.append(contentsOf: nextValue())
  }
}

private final class EditorHitRegions {
  var areas: [CGRect] = []
}

private extension View {
  func editorInteractiveArea() -> some View {
    contentShape(Rectangle()).background {
      GeometryReader { geometry in
        Color.clear.preference(key:EditorHitAreas.self,value:[geometry.frame(in:.named("editor-chrome"))])
      }.allowsHitTesting(false)
    }
  }
}

struct EditorChrome: View {
  static let fonts = NSFontManager.shared.availableFontFamilies.sorted()
  private struct FontChoices: View {
    @Binding var selection: String
    var body: some View {
      Picker(L10n.text("Fuente"), selection: $selection) {
        Text(L10n.text("Sistema")).tag("System")
        ForEach(EditorChrome.fonts, id: \.self) { Text($0).tag($0) }
      }
    }
  }
  @ObservedObject var model: SceneEditorModel
  let finish: (Bool) -> Void
  var availableHeight: CGFloat? = nil
  @Environment(\.accessibilityReduceMotion) private var reduceMotion
  @AppStorage("editorInstructionsHidden") private var instructionsHidden=false
  @State private var instructionsDismissed=false
  @State private var tutorialReadyToSave=false
  fileprivate let hitRegions=EditorHitRegions()
  var body: some View {
    ZStack(alignment: .topTrailing) {
      if model.tutorial {
        tutorialCard.editorInteractiveArea().frame(maxWidth:.infinity,maxHeight:.infinity,alignment:.topLeading).padding(18)
      }
      if !model.tutorial && !instructionsHidden && !instructionsDismissed {
        instructionsCard.editorInteractiveArea()
          .padding(18).frame(maxWidth:.infinity,maxHeight:.infinity,alignment:.topLeading)
      }
      if model.timeState != nil{
        TimePulsePanel(model:model).padding(18).frame(width:290).background(.regularMaterial,in:RoundedRectangle(cornerRadius:14)).editorInteractiveArea().padding().transition(.move(edge:.trailing).combined(with:.opacity))
      }else if model.inspector {
        VStack(alignment: .leading, spacing: 10) {
          Text(L10n.text("Objetos")).font(.title2.bold())
          Text(L10n.text("Arrastra ⠿ para ordenar · arriba queda delante")).font(.caption)
          if let item=model.item, !item.isBackground {
            HStack {
              Button(L10n.text("Al fondo")) { model.sendToBack() }
              Spacer()
              Button(L10n.text("Al frente")) { model.bringToFront() }
            }
          }
          LayerTable(model:model).frame(height:180)
          ScrollViewReader{scroll in
            ScrollView{properties}
              .onChange(of:model.tutorialPropertiesRequest){_,_ in
                DispatchQueue.main.async{withAnimation(reduceMotion ? nil : .easeInOut(duration:0.22)){scroll.scrollTo("orb-type",anchor:.top)}}
              }
          }
          Divider()
          HStack(spacing:6) {
            Button(L10n.text("Fondo")) {
              model.selected=model.document.items.first(where: { $0.isBackground })?.id
            }
            Button { instructionsHidden=false; instructionsDismissed=false } label: {
              Image(systemName:"questionmark.circle")
            }.accessibilityLabel(L10n.text("Mostrar instrucciones del editor"))
              .help(L10n.text("Mostrar instrucciones del editor"))
              .disabled(model.tutorial)
            Spacer()
            Text("WirePulse "+(Bundle.main.infoDictionary?["CFBundleShortVersionString"] as? String ?? ""))
              .font(.caption2).foregroundStyle(.secondary).lineLimit(1)
          }
        }.padding().frame(width: 290).frame(maxHeight: max(160, (availableHeight ?? model.size.height) - 120)).background(
          .regularMaterial, in: RoundedRectangle(cornerRadius: 14)
        ).editorInteractiveArea().padding()
      }
      VStack {
        Spacer()
        HStack {
          Menu(L10n.text("＋ Añadir")) {
            ForEach(SceneDocument.addableKinds, id: \.0) { kind in Button(L10n.text(kind.1)) { model.add(kind.0) }.disabled(!model.canAdd(kind.0)) }
          }.fixedSize(horizontal:true,vertical:false)
          Button(L10n.text("↶")) { model.history(true) }
          Button(L10n.text("↷")) { model.history(false) }
          Toggle(L10n.text("Magnetismo"), isOn: $model.snap).fixedSize()
          Button(L10n.text("Duplicar")) { model.duplicate() }.disabled(model.item == nil || model.item?.locked == true || model.item?.isBackground == true)
          Button(L10n.text("Eliminar objeto")) { model.delete() }.disabled(
            model.item == nil || model.item?.locked == true || model.item?.isBackground == true)
          Button(L10n.text("Propiedades")) { withAnimation(reduceMotion ? nil : .easeInOut(duration:0.18)){model.inspector.toggle()} }
          if !model.tutorialSession{TimePulseButton(model:model)}
          Button(L10n.text("Cancelar")) { finish(false) }.keyboardShortcut(.cancelAction)
          Button(L10n.text("Guardar diseño")) { finish(true) }.keyboardShortcut("s",modifiers:.command).buttonStyle(.borderedProminent)
        }.padding(12).background(.regularMaterial, in: RoundedRectangle(cornerRadius: 14)).editorInteractiveArea().padding()
      }.frame(maxWidth: .infinity, maxHeight: .infinity).disabled(model.timeState != nil)
    }.coordinateSpace(name:"editor-chrome")
      .onPreferenceChange(EditorHitAreas.self){hitRegions.areas=$0.filter{$0.minX.isFinite && $0.minY.isFinite && $0.width.isFinite && $0.height.isFinite}}
      .onChange(of:model.tutorialHasOrb){_,hasOrb in if !hasOrb{tutorialReadyToSave=false}}
  }
  private var instructionsCard: some View {
    VStack(alignment:.leading,spacing:7) {
      Text(L10n.text("Instrucciones del editor")).font(.headline)
      ForEach([
        "Clic para seleccionar. Arrastra para mover, usa los tiradores para cambiar el tamaño y el punto exterior para girar.",
        "Doble clic para alternar la selección exclusiva.",
        "Desliza con dos dedos para desplazar y pellizca para ampliar. Con el marco naranja, los gestos mueven, amplían o giran el objeto.",
        "⌘D duplica · Suprimir elimina · ⌘Z deshace · ⇧⌘Z rehace · ⌘S guarda.",
        "Activa Magnetismo en la barra inferior para alinear los objetos."
      ],id:\.self) { Text(L10n.text($0)).font(.caption).fixedSize(horizontal:false,vertical:true) }
      HStack {
        Button(L10n.text("Ocultar")) { instructionsDismissed=true }
        Button(L10n.text("No volver a mostrar")) { instructionsHidden=true }
      }
    }.padding(12).frame(width:284,alignment:.leading)
      .background(.regularMaterial,in:RoundedRectangle(cornerRadius:10))
  }

  private var tutorialCard:some View {
    let personalize=model.tutorialHasOrb && !tutorialReadyToSave
    let asset=personalize ? "tutorial-mac-orb":model.tutorialHasOrb ? "tutorial-mac-save":"tutorial-mac-add"
    let title=personalize ? "Personaliza el orbe":model.tutorialHasOrb ? "Guardar diseño":"Añade tu primer orbe"
    let hint=personalize ? "En Propiedades, elige Original u Orbe con imagen. Prueba el color y el gradiente en Original, o elige una imagen y ajusta la opacidad. Con Canal de audio eliges si reacciona al lado izquierdo, al derecho o a ambos.":model.tutorialHasOrb ? "Mueve el lienzo con dos dedos y pellizca para ampliar. Haz doble clic en el orbe para activar el marco naranja. Ahora esos gestos mueven y amplían el orbe. Gíralo con dos dedos o con el punto de giro. El fondo se edita al final de Objetos. Pulsa «Guardar diseño».":"Abre «Añadir» en la barra inferior y elige «Orbe»."
    return VStack(alignment:.leading,spacing:9){
      Text(L10n.text(title)).font(.title2.bold())
      if let url=Bundle.main.url(forResource:asset,withExtension:"png"),let image=NSImage(contentsOf:url){
        Image(nsImage:image).resizable().scaledToFit().frame(maxHeight:94)
          .clipShape(RoundedRectangle(cornerRadius:8))
      }
      Text(L10n.text(hint)).fixedSize(horizontal:false,vertical:true)
      if personalize {
        Button(L10n.text("Ver propiedades del orbe")){model.showTutorialProperties()}
        Button(L10n.text("Siguiente")){tutorialReadyToSave=true}
      } else if model.tutorialHasOrb {
        Text(L10n.text("Si algo no va como debería, usa «Reportar un error en GitHub» en la barra lateral de Ajustes. Se agradece mucho la información que puedas aportar.")).font(.caption).foregroundStyle(.secondary).fixedSize(horizontal:false,vertical:true)
      }
      Button(L10n.text("Cerrar guía")){model.tutorial=false}
    }.padding(16).frame(width:300,alignment:.leading)
      .background(.regularMaterial,in:RoundedRectangle(cornerRadius:14))
  }
  @ViewBuilder var properties: some View {
    if let item = model.item {
      LazyVStack(alignment: .leading, spacing: 8) {
        Text(L10n.text("Propiedades generales")).font(.headline)
        Button(L10n.text("Restaurar diales")) { model.change { $0.restoreDials() } }
        TextField(L10n.text("Nombre"), text: binding(item.name) { $0.name = $1 })
        Toggle(L10n.text("Visible"), isOn: binding(item.visible) { $0.visible = $1 })
        Toggle(L10n.text("Bloquear posición"), isOn: binding(item.locked) { $0.locked = $1 })
        if !item.isBackground {
        if !item.locked && !model.transferDisplays.isEmpty {
          ForEach([false,true],id:\.self){copy in
            Menu(L10n.text(copy ? "Copiar a otra pantalla" : "Mover a otra pantalla")) {
              ForEach(model.transferDisplays,id:\.key){destination in
                Button(destination.name){model.transferToDisplay(destination.key,copy:copy)}
              }
            }.fixedSize()
          }
        }
        Toggle(L10n.text("Mantener proporciones"), isOn: binding(item.keepAspect) { $0.keepAspect = $1 })
        Grid(horizontalSpacing:4,verticalSpacing:4) {
          GridRow {
            Button("↶ 90°") { model.change { $0.rotation -= 90 } }
            Button("↑") { model.change { $0.flipY = true } }.help(L10n.text("Invertir arriba"))
            Button("↷ 90°") { model.change { $0.rotation += 90 } }
          }
          GridRow {
            Button("←") { model.change { $0.flipX = true } }.help(L10n.text("Invertir a la izquierda"))
            Button(L10n.text("Sin giro")) { model.change { $0.rotation = 0 } }
            Button("→") { model.change { $0.flipX = false } }.help(L10n.text("Invertir a la derecha"))
          }
          GridRow {
            Button(L10n.text("Centrar")) {
            guard let item=model.item, item.x != (1-item.width)/2 || item.y != (1-item.height)/2 else{return}
            NSHapticFeedbackManager.defaultPerformer.perform(.alignment, performanceTime:.now)
            model.change {
              $0.x = (1 - $0.width) / 2
              $0.y = (1 - $0.height) / 2
            }
            }
            Button("↓") { model.change { $0.flipY = false } }.help(L10n.text("Invertir abajo"))
            Button(L10n.text("Encajar")) {
            model.change {
              var r = $0.rect(model.size)
              let scale = min(
                model.size.width * 0.85 / r.width, model.size.height * 0.85 / r.height)
              r.size.width *= scale
              r.size.height *= scale
              r.origin = CGPoint(
                x: (model.size.width - r.width) / 2, y: (model.size.height - r.height) / 2)
              $0.setRect(r, model.size)
            }
            }
          }
        }
        }
        Text(L10n.text("Opacidad"))
        HapticSlider(value: binding(item.opacity) { $0.opacity = $1 }, in: 0...1,onEditingChanged:gesture)
        Text(L10n.text("Apariencia y comportamiento")).font(.headline)
        if item.kind == "text" {
          TextEditor(text: binding(item.text) { $0.text = $1 }).frame(height: 80)
          ColorPropertyView(title:"Color",color:binding(item.color){$0.color=$1},gradient:binding(item.gradients["color"] ?? GradientSpec()){$0.gradients["color"]=$1},gesture:gesture,inlineGradient:true)
        }
        if item.kind == "text" || item.kind == "clock" || item.kind == "lyrics" {
          FontChoices(selection: binding(item.font) { $0.font = $1 })
        }
        if item.kind == "card" {
          Picker(L10n.text("Leer metadatos de"), selection: Binding(get:{model.mediaConfiguration.mediaSource},set:{model.mediaConfiguration.mediaSource=$0;model.draft.mediaSource=$0})) {
            ForEach(["Automático","Ninguno","Apple Music","Spotify","Cider"], id: \.self) { source in Text(L10n.text(source)).tag(source) }
          }
        }
        if item.kind == "lyrics" {
          Toggle(L10n.text("Ocultar si no se encuentra la letra"),isOn:binding(item.hideMissingLyrics){$0.hideMissingLyrics=$1})
          Text(L10n.text("Tamaño de texto (0 = automático)"))
          HapticSlider(value:binding(item.textSize){$0.textSize=$1},in:0...512,step:1,onEditingChanged:gesture)
          ColorPropertyView(title:"Color del texto",color:binding(item.color){$0.color=$1},
            gradient:binding(item.gradients["color"] ?? GradientSpec()){$0.gradients["color"]=$1},gesture:gesture,inlineGradient:true)
        }
        if item.kind == "background" {
          Picker(L10n.text("Tipo"),selection:binding(item.backgroundMode){$0.selectBackground($1)}) {
            Text(L10n.text("Estrellas")).tag("stars")
            Text(L10n.text("Malla")).tag("mesh")
            Text("Neko Rain").tag("neko")
            Text("Aurora").tag("aurora")
            Text("Gaia").tag("gaia")
            Text(L10n.text("Gradiente de portada")).tag("cover")
            Text(L10n.text("Gradiente personalizado")).tag("custom")
            Text(L10n.text("Foto/Video")).tag("media")
            Text(L10n.text("Fondo del sistema")).tag("desktop")
          }
          if item.mediaBackground {
            Button(L10n.text("Foto/Video")) {model.chooseLayerMedia(video:true)}
          }
          if item.mediaBackground || item.backgroundMode=="desktop" {
            Toggle(L10n.text("Pulso de brillo"),isOn:binding(item.mediaPulse){$0.mediaPulse=$1})
            if item.mediaPulse {
              Text(L10n.text("Intensidad"))
              HapticSlider(value:binding(item.mediaPulseIntensity){$0.mediaPulseIntensity=$1},in:0...100,onEditingChanged:gesture)
            }
            Text(L10n.text("Oscurecimiento"))
            HapticSlider(value:binding(item.mediaDim){$0.mediaDim=$1},in:0...100,onEditingChanged:gesture)
          } else if item.backgroundMode == "custom" {
            GradientEditorView(
              gradient:binding(item.gradients["color"] ?? GradientSpec()){$0.gradients["color"]=$1},
              start:"#361870",gesture:gesture,alwaysGradient:true,inline:true)
          }
          if ["cover","custom"].contains(item.backgroundMode) {
            Text(L10n.text("Brillo del gradiente"))
            HapticSlider(value:binding(item.coverBrightness){$0.coverBrightness=$1},in:0...100,onEditingChanged:gesture)
            Text(L10n.text("Velocidad de animación"))
            HapticSlider(value:binding(item.gradientSpeed){$0.gradientSpeed=$1},in:0.1...3,step:0.1,onEditingChanged:gesture)
          }
        }
        if item.kind == "orb" {
          Picker(L10n.text("Tipo de orbe"),selection:binding(item.orbMode){$0.orbMode=$1}) {
            Text(L10n.text("Original")).tag("original")
            Text(L10n.text("Orbe con imagen")).tag("image")
          }.id("orb-type")
          if item.imageOrb {
            Button(L10n.text("Añadir imagen o GIF")) { model.chooseLayerMedia() }
          }
        }
        if item.kind == "spectrum" || item.kind == "orb" {
          Picker(L10n.text("Canal de audio"),selection:binding(item.audioChannel){$0.audioChannel=$1}) {
            Text(L10n.text("Ambos")).tag("both")
            Text(L10n.text("Izquierdo")).tag("left")
            Text(L10n.text("Derecho")).tag("right")
          }
        }
        if item.kind == "spectrum" {
          Picker(L10n.text("Tipo de espectro"),selection:binding(item.spectrumMode){$0.spectrumMode=$1}) {
            Text(L10n.text("Original")).tag("original")
            Text(L10n.text("Minimalista")).tag("minimal")
          }
          if item.spectrumMode == "minimal" {
            ColorPicker(L10n.text("Color minimalista"),selection:Binding(
              get:{Color(nsColor:NSColor(hex:item.color))},
              set:{color in model.change{$0.color=NSColor(color).hex}}
            ))
          }
        }
        let group = item.renderingKind=="gaia" ? "Gaia" : item.kind=="avatar" ? "Avatar 3D" :
          item.kind == "orb"
          ? "Orbe"
          : item.kind == "spectrum"
            ? "Espectro"
            : item.kind == "card" ? "Tarjeta" : item.kind == "clock" ? "Reloj" : "Fondo animado"
        if !["text", "image", "widget", "lyrics"].contains(item.kind)
          && !(item.kind == "background" && !["stars","mesh","neko","aurora","gaia"].contains(item.backgroundMode)) {
          ForEach(
            controls.filter {
              $0.group == group && !SceneDocument.layoutKeys.contains($0.id)
                && (!item.imageOrb || $0.id == "pulse")
                && !(item.kind == "spectrum" && item.spectrumMode == "minimal" && $0.id == "segmented")
                && !["sphere", "spectrum", "card", "clockshow", "bgshow"].contains($0.id)
                && (!["bgsize","bgspin","bgdensity"].contains($0.id) || ["stars","neko"].contains(item.renderingKind))
                && ($0.id != "bgcollision" || item.renderingKind == "neko")
                && (!["bgwave","bgcurtain"].contains($0.id) || item.renderingKind == "aurora")
                && ($0.id != "bgspacing" || item.renderingKind == "mesh")
                && (item.renderingKind != "aurora" || !["bgdirection","bgline"].contains($0.id))
            }
          ) { spec in style(spec) }
        }
        if item.kind=="text"{
          Text(L10n.text("Tamaño de texto (0 = automático)"));HapticSlider(value:binding(item.textSize){$0.textSize=$1},in:0...512,step:1,onEditingChanged:gesture)
          Toggle(L10n.text("Negrita"),isOn:binding(item.textBold){$0.textBold=$1});Toggle(L10n.text("Cursiva"),isOn:binding(item.textItalic){$0.textItalic=$1})
          Picker(L10n.text("Alineación"),selection:binding(item.textAlign){$0.textAlign=$1}){Text(L10n.text("Izquierda")).tag("left");Text(L10n.text("Centro")).tag("center");Text(L10n.text("Derecha")).tag("right")}
          Picker(L10n.text("Animación de texto"),selection:binding(item.textAnimation){$0.textAnimation=$1}){Text(L10n.text("Sin animación")).tag("none");Text(L10n.text("Flotar")).tag("float");Text(L10n.text("Pulso")).tag("pulse");Text(L10n.text("Máquina de escribir")).tag("typewriter");Text(L10n.text("Desplazar")).tag("scroll")}
          Text(L10n.text("Velocidad de animación"));HapticSlider(value:binding(item.textSpeed){$0.textSpeed=$1},in:0.1...5,step:0.1,onEditingChanged:gesture)
          Text(L10n.text("Distancia de animación"));HapticSlider(value:binding(item.textDistance){$0.textDistance=$1},in:0...200,step:1,onEditingChanged:gesture)
        }
      }
    } else {
      Text(L10n.text("Selecciona un objeto para editarlo."))
    }
  }
  func gesture(_ active:Bool){if active{model.beginGesture()}else{model.endGesture()}}
  func binding<T>(_ fallback: T, _ change: @escaping (inout SceneItem, T) -> Void) -> Binding<T> {
    Binding(get: { fallback }, set: { value in model.change { change(&$0, value) } })
  }
  @ViewBuilder func style(_ spec: ControlSpec) -> some View {
    if spec.id=="gHour" { GaiaLocationControl() }
    if spec.id=="aShader" || spec.id=="aState" {
      let names=spec.id=="aState" ? ["Automático","Reposo","Sentado","Escucha","Ritmo","Entusiasmo","Baile aleatorio","Cansancio","Sueño","Despertar","Baile 1","Baile 2","Breakdance"] : ["Sin iluminación","Canal Mii","Wii Play","Resort","Wii Room","Simple","3DS","Wii U","Switch"]
      Picker(L10n.text(spec.title),selection:Binding<Int>(get:{
        if case .number(let n)=model.item?.style[spec.id]{return Int(min(Double(names.count-1),max(0,n)))}
        return spec.id=="aState" ? 0 : 8
      },set:{index in model.change{$0.style[spec.id] = .number(Double(index))}})){
        ForEach(names.indices,id:\.self){i in Text(L10n.text(names[i])).tag(i)}
      }
    }else{
    switch spec.kind {
    case .color:
      ColorPropertyView(title:spec.title,color:Binding(get:{if case .string(let value)=model.item?.style[spec.id]{return value};return model.draft.colors[spec.id] ?? (spec.id=="bgbase" ? "#000000" : "#ffffff")},set:{value in model.change{$0.style[spec.id] = .string(value)}}),gradient:Binding(get:{model.item?.gradients[spec.id] ?? GradientSpec()},set:{value in model.change{$0.gradients[spec.id]=value}}),gesture:gesture,inlineGradient:true)
    case .toggle:
      Toggle(L10n.text(spec.title),
        isOn: Binding(
          get: {
            if case .number(let n) = model.item?.style[spec.id] { return n > 0.5 }
            if case .bool(let b) = model.item?.style[spec.id] { return b }
            if let n=spatialDefaults[spec.id]{return n>0.5};return model.draft.on(spec.id)
          }, set: { value in model.change { $0.style[spec.id] = .number(value ? 1 : 0) } }))
    case .slider(let lo, let hi, let step):
      Text(L10n.text(spec.title))
      HapticSlider(
        value: Binding(
          get: {
            if case .number(let n) = model.item?.style[spec.id] { return min(hi, max(lo, n)) }
            return min(hi,max(lo,spatialDefaults[spec.id] ?? model.draft.n(spec.id)))
          }, set: { value in model.change { $0.style[spec.id] = .number(value) } }), in: lo...hi,
        step: step,onEditingChanged:gesture)
    case .image: EmptyView()
    }
    }
  }
}
final class SceneEditorWindow: NSWindow,NSWindowDelegate {
  var liveScene:((NSScreen,Configuration)->SceneRoot?)?
  // Record the usable area before presentation mode hides the Dock.
  private let desktopAreas=Dictionary(uniqueKeysWithValues:NSScreen.screens.map{(displayKey($0),$0.visibleFrame)})
  func workArea(_ display:NSScreen)->CGRect {
    let v=display.visibleFrame, f=display.frame
    guard let saved=desktopAreas[displayKey(display)] else{return v}
    if v.minX>f.minX+2 || v.maxX<f.maxX-2 || v.minY>f.minY+2 {return v}
    return saved.intersection(f)
  }
  private var previewScene:SceneRoot?,previewBackground:BackgroundMedia?
  let model: SceneEditorModel
  var subscription: AnyCancellable?
  private var backdropSubscription:AnyCancellable?
  private weak var editorViewport:EditorViewport?
  private weak var editorChrome:NSView?
  private var closingEditor=false
  var onFinish:(()->Void)?
  var onTutorialCompleted:(()->Void)?
  private let initial: SceneDocument
  private var previousPresentation: NSApplication.PresentationOptions?
  func enterEditingPresentation() {
    guard previousPresentation == nil else { return }
    let options = NSApp.presentationOptions
    previousPresentation = options
    NSApp.presentationOptions = options.subtracting([.autoHideDock,.autoHideMenuBar])
      .union([.hideDock,.hideMenuBar])
  }
  init(screen: NSScreen, config: Configuration, mediaConfiguration: Configuration? = nil, audio: SystemAudio, media: NowPlaying, tutorial:Bool=false,clean:Bool=false) {
    model = SceneEditorModel(config, screen.frame.size, mediaConfiguration: mediaConfiguration)
    if tutorial {
      let layout=SceneDocument.startingLayout(clean:clean) ?? SceneDocument(items:model.document.items.filter{$0.kind != "orb"})
      model.document=layout
      model.draft.backgroundPath=""
      model.selected=nil
    }
    initial = model.document
    super.init(
      contentRect: screen.frame, styleMask: [.borderless], backing: .buffered, defer: false)
    delegate=self
    model.window = self
    model.tutorialSession = tutorial
    model.tutorial = tutorial
    isReleasedWhenClosed = false
    level = .floating
    title = L10n.text("WirePulse · Editar escritorio")
    let root = NSView(frame: CGRect(origin: .zero, size: screen.frame.size))
    root.wantsLayer = true
    let backdrop=EditorMeshView(frame:root.bounds)
    root.addSubview(backdrop)
    let viewport=EditorViewport(frame:root.bounds)
    editorViewport=viewport;model.timeMesh=backdrop;model.timeViewport=viewport
    viewport.autoresizingMask=[.width,.height]
    root.addSubview(viewport)
    let document=viewport.document
    document.wantsLayer=true
    document.layer?.backgroundColor=model.draft.color("backgroundcolor").cgColor
    if !model.draft.backgroundPath.isEmpty {
      let media=BackgroundMedia(frame:root.bounds);media.autoresizingMask=[.width,.height];media.load(model.draft.backgroundPath);document.addSubview(media);previewBackground=media
      let dim = NSView(frame: root.bounds)
      dim.wantsLayer = true
      dim.autoresizingMask=[.width,.height]
      dim.layer?.backgroundColor = NSColor.black.withAlphaComponent(config.n("dim") / 100).cgColor
      document.addSubview(dim)
    }
    contentView = root
    backdropSubscription=backdrop.bind(to:viewport,draft:model.draft)
    let preview = NSView(frame: root.bounds)
    preview.autoresizingMask = [.width, .height]
    document.addSubview(preview)
    let canvas = EditorCanvasView(model)
    canvas.viewport=viewport
    viewport.input=canvas
    canvas.finishSession={[weak self] in self?.finish($0)}
    document.addSubview(canvas)
    viewport.layoutEditorInput()
    let frame = Self.editingControlsFrame(screen: screen.frame, safeTop: screen.safeAreaInsets.top)
    model.selectionCanvas = canvas
    subscription = model.objectWillChange.sink { [weak canvas] _ in
      DispatchQueue.main.async { canvas?.needsDisplay = true }
    }
    // Let AppKit display the editor before building its potentially expensive scene.
    DispatchQueue.main.async { [weak self, weak preview] in
      guard let self, let preview, self.isVisible else { return }
      let scene = self.liveScene?(screen,self.model.draft) ?? SceneRoot(frame: preview.bounds, config: self.model.draft, audio: audio, media: media)
      scene.autoresizingMask = [.width, .height]
      scene.layer?.masksToBounds=false
      self.previewScene = scene
      preview.addSubview(scene)
      self.editorViewport?.enterEditor { [weak self] in
        guard let self, !self.closingEditor, let root = self.contentView else { return }
        let chrome = EditorHostingView(
          rootView: EditorChrome(model: self.model, finish: { [weak self] save in self?.finish(save) }, availableHeight: frame.height))
        chrome.sizingOptions=[]
        chrome.frame = frame
        chrome.autoresizingMask=[.width,.height]
        root.addSubview(chrome)
        self.editorChrome=chrome
      }
    }
  }
  private final class SecondaryCanvasWindow: NSWindow { override var canBecomeKey: Bool { true } }
  private var secondaryCanvases: [String:(window: NSWindow, scene: SceneRoot, background: BackgroundMedia?, updates: AnyCancellable, backdrop: AnyCancellable, viewport: EditorViewport, toolbar: NSView)] = [:]
  func updateSecondaryCanvases(_ screens: [NSScreen],audio: SystemAudio,media: NowPlaying) {
    let desired=Dictionary(uniqueKeysWithValues:screens.map{(displayKey($0),$0)})
    for key in Array(secondaryCanvases.keys) where desired[key] == nil {
      if let canvas=secondaryCanvases.removeValue(forKey:key) {
        canvas.scene.leaveEditor()
        canvas.background?.suspend(true)
        canvas.window.close()
      }
    }
    for (key,screen) in desired {
      guard !closingEditor else{continue}
      if let existing=secondaryCanvases[key] {
        existing.window.setFrame(screen.frame,display:true)
        continue
      }
      let window=SecondaryCanvasWindow(contentRect:screen.frame,styleMask:[.borderless],backing:.buffered,defer:false)
      window.isReleasedWhenClosed=false
      window.level = .floating
      let canvasModel:SceneEditorModel
      if let target=model.transferPreview(key){
        let peer=SceneEditorModel(target,screen.frame.size,mediaConfiguration:model.mediaConfiguration,sharedDraft:target)
        peer.globalSession=model
        peer.window=window
        canvasModel=peer
      } else {
        canvasModel=model
      }
      let root=NSView(frame:CGRect(origin:.zero,size:screen.frame.size))
      root.wantsLayer=true
      let backdrop=EditorMeshView(frame:root.bounds)
      root.addSubview(backdrop)
      let viewport=EditorViewport(frame:root.bounds)
      viewport.autoresizingMask=[.width,.height]
      root.addSubview(viewport)
      let document=viewport.document
      document.wantsLayer=true
      document.layer?.backgroundColor=canvasModel.draft.color("backgroundcolor").cgColor
      var background: BackgroundMedia?
      if !canvasModel.draft.backgroundPath.isEmpty {
        let view=BackgroundMedia(frame:root.bounds)
        view.autoresizingMask=[.width,.height]
        view.load(canvasModel.draft.backgroundPath)
        document.addSubview(view)
        background=view
      }
      let scene=liveScene?(screen,canvasModel.draft) ?? SceneRoot(frame:root.bounds,config:canvasModel.draft,audio:audio,media:media)
      scene.autoresizingMask=[.width,.height]
      scene.layer?.masksToBounds=false
      document.addSubview(scene)
      if canvasModel.originalThumbnail == nil,let window=(NSApp.delegate as? AppDelegate)?.desktopWindow(canvasModel.original){canvasModel.originalThumbnail=TimePulse.thumbnail(window)}
      let input=EditorCanvasView(canvasModel,size:screen.frame.size)
      input.viewport=viewport
      viewport.input=input
      input.finishSession={[weak self] in self?.finish($0)}
      document.addSubview(input)
      viewport.layoutEditorInput()
      let toolbar=NSHostingView(rootView:HStack{
        if canvasModel === self.model && self.model.timeViewport === viewport{TimePulseButton(model:canvasModel)}
        Button(L10n.text("↶ Deshacer")){[weak self] in self?.model.history(true)}
        Button(L10n.text("↷ Rehacer")){[weak self] in self?.model.history(false)}
        Button(L10n.text("Cancelar")){[weak self] in self?.finish(false)}
        Button(L10n.text("Guardar diseño")){[weak self] in self?.finish(true)}.buttonStyle(.borderedProminent)
      }.padding(8).background(.regularMaterial,in:RoundedRectangle(cornerRadius:10)))
      toolbar.frame.size=toolbar.fittingSize
      toolbar.sizingOptions=[]
      toolbar.frame.origin=CGPoint(x:(root.bounds.width-toolbar.frame.width)/2,y:12)
      toolbar.autoresizingMask=[.minXMargin,.maxXMargin,.maxYMargin]
      root.addSubview(toolbar)
      window.contentView=root
      let updates=Publishers.Merge(canvasModel.objectWillChange,canvasModel.draft.objectWillChange).sink{[weak input] _ in DispatchQueue.main.async{input?.needsDisplay=true}}
      secondaryCanvases[key]=(window,scene,background,updates,backdrop.bind(to:viewport,draft:canvasModel.draft),viewport,toolbar)
      window.orderFront(nil)
      viewport.enterEditor(reserveInspector: false)
    }
  }
  func windowShouldClose(_ sender:NSWindow)->Bool{finish(false);return false}
  func windowWillClose(_ notification:Notification){for entry in secondaryCanvases.values{entry.scene.leaveEditor();entry.background?.suspend(true);entry.window.close()};secondaryCanvases.removeAll();if let previousPresentation{NSApp.presentationOptions=previousPresentation;self.previousPresentation=nil};previewScene?.leaveEditor();previewBackground?.suspend(true);if NSColorPanel.sharedColorPanelExists{NSColorPanel.shared.orderOut(nil)};onFinish?();onFinish=nil}
  static func editingControlsFrame(screen: CGRect, safeTop: CGFloat) -> CGRect {
    CGRect(origin: .zero, size: CGSize(width: screen.width, height: screen.height - safeTop))
  }
  override var canBecomeKey: Bool { true }
  override var canBecomeMain: Bool { true }
  func finish(_ save: Bool) {
    guard !closingEditor else{return}
    if !save && (model.document != initial || model.hasTransfers) {
      let alert = NSAlert()
      alert.messageText = L10n.text("¿Descartar los cambios del diseño?")
      alert.addButton(withTitle: L10n.text("Seguir editando"))
      alert.addButton(withTitle: L10n.text("Descartar"))
      if alert.runModal() != .alertSecondButtonReturn { return }
    }
    closingEditor=true
    let completedTutorial=save && model.tutorialHasOrb
    if !save {model.restoreForDiscard()}
    editorChrome?.isHidden=true
    for entry in secondaryCanvases.values {
      entry.toolbar.isHidden=true
      entry.viewport.returnToDesktop()
    }
    let complete:()->Void = {[weak self] in
      guard let self else{return}
      if save {self.model.save()}
      self.orderOut(nil)
      self.close()
      if completedTutorial{self.onTutorialCompleted?()}
    }
    if let editorViewport {editorViewport.returnToDesktop(completion:complete)} else {complete()}
  }
}

final class EditorHostingView: NSHostingView<EditorChrome> {
  override func hitTest(_ point: NSPoint) -> NSView? {
    let local=convert(point,from:superview)
    let swiftPoint=CGPoint(x:local.x-bounds.minX,y:isFlipped ? local.y-bounds.minY:bounds.maxY-local.y)
    guard rootView.hitRegions.areas.contains(where:{$0.contains(swiftPoint)}) else{return nil}
    return super.hitTest(point) ?? self
  }
}
