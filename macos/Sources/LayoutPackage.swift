import AppKit
import CryptoKit
import UniformTypeIdentifiers

struct LayoutPackage:Codable {
 var format="wirepulse-layout"
 var version=2
 var title:String?,description:String?,tags:String?
 var importedCharacter:URL?
 var scene=SceneDocument()
 var snap=true
 var background=Background()
 struct Background:Codable{var color="#000000",asset="",dim=0.0;var gradient:GradientSpec?=nil}
 static let limit=2*1024*1024*1024
 static func relative(_ name:String)throws->String{guard !name.isEmpty,!name.hasPrefix("/"),!name.contains("\\"),!name.contains(":"),!name.split(separator:"/").contains(where:{$0==".." || $0=="."}) else{throw SceneAssets.failure("Ruta no válida en el layout.")};return name}
 static func run(_ executable:String,_ arguments:[String],directory:URL?=nil)throws{let process=Process();process.executableURL=URL(fileURLWithPath:executable);process.arguments=arguments;process.currentDirectoryURL=directory;process.standardOutput=FileHandle.nullDevice;process.standardError=FileHandle.nullDevice;try process.run();process.waitUntilExit();guard process.terminationStatus==0 else{throw SceneAssets.failure("No se pudo procesar el archivo de layout.")}}
 static func export(to target:URL,config:Configuration,size:CGSize,community:Bool=false,metadata:[String]?=nil,character:URL?=nil)throws{
  let fm=FileManager.default,stage=fm.temporaryDirectory.appendingPathComponent("wirepulse-layout-"+UUID().uuidString,isDirectory:true),temporary=target.deletingLastPathComponent().appendingPathComponent(UUID().uuidString+".zip")
  try fm.createDirectory(at:stage,withIntermediateDirectories:true);defer{try? fm.removeItem(at:stage);try? fm.removeItem(at:temporary)}
  var package=LayoutPackage(scene:config.scene ?? SceneDocument.migrate(config,size));if let fields=metadata,fields.count==3{package.title=fields[0];package.description=fields[1];package.tags=fields[2]};package.snap=config.editorSnap;package.background.color=config.colors["backgroundcolor"] ?? "#000000";package.background.dim=config.n("dim");package.background.gradient=config.gradient("backgroundcolor")
  var included=[String:String](),count=0,total=0
  func copy(_ file:URL,_ name:String)throws{_=try relative(name);let data=try file.resourceValues(forKeys:[.isSymbolicLinkKey,.fileSizeKey]);guard data.isSymbolicLink != true else{throw SceneAssets.failure("No se admiten enlaces en el layout.")};count+=1;total+=data.fileSize ?? 0;guard count<=2048,total<=limit else{throw SceneAssets.failure("Layout demasiado grande (2 GB / 2048 archivos).")};let destination=stage.appendingPathComponent(name);try fm.createDirectory(at:destination.deletingLastPathComponent(),withIntermediateDirectories:true);try fm.copyItem(at:file,to:destination)}
  func include(_ source:String,widget:Bool=false)throws->String{if source.isEmpty{return ""};try validateMedia(source,widget);let key=(widget ? "widget:" : "file:")+source;if let cached=included[key]{return cached};let file=URL(fileURLWithPath:source).resolvingSymlinksInPath(),prefix="assets/"+UUID().uuidString+"/";var result=prefix+(community ? "media."+file.pathExtension.lowercased():file.lastPathComponent)
   if widget{let root=SceneAssets.widgetRoot(for:file)
    let files=fm.enumerator(at:root,includingPropertiesForKeys:[.isSymbolicLinkKey,.isDirectoryKey]);while let entry=files?.nextObject() as? URL{let values=try entry.resourceValues(forKeys:[.isSymbolicLinkKey,.isDirectoryKey]);guard values.isSymbolicLink != true else{throw SceneAssets.failure("El widget contiene enlaces.")};if values.isDirectory != true{try copy(entry,prefix+String(entry.resolvingSymlinksInPath().path.dropFirst(root.path.count+1)))}};result=prefix+String(file.path.dropFirst(root.path.count+1))
   }else{try copy(file,result)};included[key]=result;return result}
  for i in package.scene.items.indices{let item=package.scene.items[i];let group=item.renderingKind=="gaia" ? "Gaia":item.kind=="avatar" ? "Avatar 3D":item.kind=="orb" ? "Orbe":item.kind=="spectrum" ? "Espectro":item.kind=="card" ? "Tarjeta":item.kind=="clock" ? "Reloj":["mesh","stars","background"].contains(item.kind) ? "Fondo animado":"";let keys=Set(controls.filter{$0.group==group && !SceneDocument.layoutKeys.contains($0.id)}.map(\.id));package.scene.items[i].style=item.style.filter{keys.contains($0.key) || (item.isBackground && (SceneItem.paletteKeys.contains($0.key) || SceneItem.storedKeys.contains($0.key)))};package.scene.items[i].asset=item.carriesAsset ? try include(item.asset,widget:item.kind=="widget"):""}
  if let character,package.scene.items.contains(where:{$0.kind=="avatar"}){
   try LocalAvatar.validate(character,"ffsd")
   try copy(character,"assets/character.ffsd")
   try LocalAvatar.validate(stage.appendingPathComponent("assets/character.ffsd"),"ffsd")
  }
  package.background.asset=try include(config.backgroundPath);try JSONEncoder().encode(package).write(to:stage.appendingPathComponent("layout.json"));try seal(stage);try run("/usr/bin/zip",["-q","-r",temporary.path,"."],directory:stage);try SceneAssets.validateZip(temporary,limit:limit);if fm.fileExists(atPath:target.path){_=try fm.replaceItemAt(target,withItemAt:temporary)}else{try fm.moveItem(at:temporary,to:target)}
 }
 static func validateMedia(_ source:String,_ widget:Bool)throws {
  let url=URL(fileURLWithPath:source)
  let ext=url.pathExtension.lowercased()
  if widget{
   guard ["html","htm"].contains(ext) else{throw SceneAssets.failure("El widget necesita una página HTML.")}
   return
  }
  let handle=try FileHandle(forReadingFrom:url);defer{try? handle.close()}
  let data=try handle.read(upToCount:16) ?? Data()
  guard data.count==16 else{throw SceneAssets.failure("Recurso incompleto.")}
  func has(_ s:String,_ index:Int=0)->Bool{data.dropFirst(index).starts(with:s.utf8)}
  let valid:Bool
  switch ext {
   case "png","apng":valid=data[0]==137 && has("PNG",1)
   case "jpg","jpeg","jfif":valid=data.starts(with:[255,216,255])
   case "gif":valid=has("GIF87a") || has("GIF89a")
   case "bmp":valid=has("BM")
   case "webp":valid=has("WEBP",8)
   case "tif","tiff":valid=has("II") || has("MM")
   case "mp4","m4v","heic","heif","avif":valid=has("ftyp",4)
   case "mov":valid=has("ftyp",4) || has("moov",4) || has("mdat",4)
   case "avi":valid=has("AVI ",8)
   case "mkv","webm":valid=data.starts(with:[26,69,223,163])
   case "wmv":valid=data.starts(with:[48,38,178,117])
   default:valid=false
  }
  guard valid else{throw SceneAssets.failure("Tipo de recurso no admitido o contenido incompatible. "+ext)}
 }
 struct VersionHeader:Decodable {let version:Int}
 static func index(_ folder:URL)throws->[String:String] {
  var result=[String:String]()
  guard let files=FileManager.default.enumerator(at:folder,includingPropertiesForKeys:[.isRegularFileKey,.fileSizeKey]) else{throw SceneAssets.failure("Paquete no disponible.")}
  for case let file as URL in files {
   let attrs=try file.resourceValues(forKeys:[.isRegularFileKey,.fileSizeKey])
   if attrs.isRegularFile != true {continue}
   let name=String(file.path.dropFirst(folder.path.count+1))
   if name=="integrity.json"{continue}
   guard name.hasPrefix("assets/") || (name=="layout.json" && (attrs.fileSize ?? 0)<=2097152) else{throw SceneAssets.failure("Entrada ajena al diseño.")}
   let handle=try FileHandle(forReadingFrom:file)
   defer{try? handle.close()}
   var hash=SHA256()
   while let data=try handle.read(upToCount:262144), !data.isEmpty {hash.update(data:data)}
   result[name]=hash.finalize().map{String(format:"%02x",$0)}.joined()
  }
  return result
 }
 static func seal(_ folder:URL)throws {
  let data=try JSONEncoder().encode(index(folder))
  guard data.count<=2097152 else{throw SceneAssets.failure("Índice excesivo.")}
  try data.write(to:folder.appendingPathComponent("integrity.json"))
 }
 static func verify(_ folder:URL)throws {
  let file=folder.appendingPathComponent("integrity.json")
  guard (try file.resourceValues(forKeys:[.fileSizeKey]).fileSize ?? 0)<=2097152,
   try JSONDecoder().decode([String:String].self,from:Data(contentsOf:file)) == index(folder)
   else{throw SceneAssets.failure("El diseño está dañado o incompleto.")}
 }
 static func load(_ source:URL,destination:URL?=nil)throws->LayoutPackage{
  let fm=FileManager.default,base=destination ?? fm.urls(for:.applicationSupportDirectory,in:.userDomainMask)[0].appendingPathComponent("WirePulse/Assets"),folder=base.appendingPathComponent("layout-"+UUID().uuidString,isDirectory:true)
  do{try SceneAssets.extractZip(source,to:folder,limit:limit)
   let manifest=folder.appendingPathComponent("layout.json");guard try manifest.resourceValues(forKeys:[.fileSizeKey]).fileSize ?? 0 <= 2097152 else{throw SceneAssets.failure("Manifiesto excesivo.")};let bytes=try Data(contentsOf:manifest);guard bytes.count<=2*1024*1024 else{throw SceneAssets.failure("Manifiesto demasiado grande.")};let version=try JSONDecoder().decode(VersionHeader.self,from:bytes).version
   guard version<=2 else{throw SceneAssets.failure("Este diseño requiere una versión más reciente de WirePulse.")}
   if version==2 {try verify(folder)}
   else if fm.fileExists(atPath:folder.appendingPathComponent("integrity.json").path){throw SceneAssets.failure("Versión incoherente.")}
   var package=try JSONDecoder().decode(LayoutPackage.self,from:bytes);guard package.format=="wirepulse-layout",(1...2).contains(package.version),package.scene.items.count<=256 else{throw SceneAssets.failure("Versión de layout no compatible.")}
   func resolve(_ name:String)throws->String{if name.isEmpty{return ""};_=try relative(name);let file=folder.appendingPathComponent(name);guard name.hasPrefix("assets/"),fm.fileExists(atPath:file.path) else{throw SceneAssets.failure("Falta un recurso del layout.")};return file.path}
   guard (package.title?.utf16.count ?? 0)<=100,(package.description?.utf16.count ?? 0)<=600,(package.tags?.utf16.count ?? 0)<=180 else{throw SceneAssets.failure("Metadatos excesivos.")}
   var ids=Set<String>();for i in package.scene.items.indices{var item=package.scene.items[i];item.cleanEffects();guard SceneDocument.kinds.contains(where:{$0.0==item.kind}),[item.x,item.y,item.width,item.height,item.rotation,item.opacity].allSatisfy(\.isFinite),item.width>0,item.height>0 else{throw SceneAssets.failure("Objeto de layout no válido.")};if version==2 && (item.id.isEmpty || ids.contains(item.id) || abs(item.x)>4 || abs(item.y)>4 || item.width>5 || item.height>5 || !(0...1).contains(item.opacity) || !(0...100).contains(package.background.dim)){throw SceneAssets.failure("Geometría o identificador no válido.")}
    if !ids.insert(item.id).inserted{item.id=UUID().uuidString};item.x=min(4,max(-4,item.x));item.y=min(4,max(-4,item.y));item.width=min(5,max(0.005,item.width));item.height=min(5,max(0.005,item.height));item.opacity=min(1,max(0,item.opacity));item.rotation=item.rotation.truncatingRemainder(dividingBy:360);item.asset=item.carriesAsset ? try resolve(item.asset):"";if !item.asset.isEmpty{try validateMedia(item.asset,item.kind=="widget")}
    for key in Array(item.style.keys){
      let id=SceneItem.storedKeys.contains(key) ? String(key.split(separator:".")[1]) : key
      guard let spec=controls.first(where:{$0.id==id}),let value=item.style[key] else{continue}
      switch spec.kind{case .slider(let lo,let hi,_):guard case .number(let n)=value,n.isFinite else{throw SceneAssets.failure("Propiedad numérica inválida.")};item.style[key] = .number(min(hi,max(lo,n)));default:break}};package.scene.items[i]=item
   }
   package.importedCharacter=nil
   let character=folder.appendingPathComponent("assets/character.ffsd")
   if package.version==2 && package.scene.items.contains(where:{$0.kind=="avatar"}) && fm.fileExists(atPath:character.path){
    try LocalAvatar.validate(character,"ffsd");package.importedCharacter=character
   }
   package.background.asset=try resolve(package.background.asset);if !package.background.asset.isEmpty{try validateMedia(package.background.asset,false)};guard package.background.dim.isFinite else{throw SceneAssets.failure("Oscurecimiento no válido.")};package.background.dim=min(100,max(0,package.background.dim));return package
  }catch{try? fm.removeItem(at:folder);throw error}
 }
 func apply(_ config:Configuration){config.designTitle=title ?? "";var migrated=scene;migrated.migrateMedia(path:background.asset,dim:background.dim);config.scene=migrated;config.gradients=background.gradient.map{["backgroundcolor":$0]} ?? [:];config.editorSnap=snap;config.colors["backgroundcolor"]=background.color;config.backgroundPath=migrated.items.contains(where:{$0.mediaBackground}) ? "":background.asset;config.values["dim"]=background.dim}
}

extension Configuration {
 @MainActor func transferLayout(importing:Bool){
  guard !layoutTransferRunning else{return}
  if NSApp.windows.contains(where:{$0 is SceneEditorWindow && $0.isVisible}){let alert=NSAlert();alert.messageText=L10n.text("Guarda o cancela el editor antes de transferir un layout.");alert.runModal();return}
  if !importing {
   let size=NSScreen.screens.first(where:{storagePrefix=="display-"+displayKey($0)+"-"})?.frame.size ?? NSScreen.main?.frame.size ?? CGSize(width:1920,height:1080)
   ShareDesign.offer(self,size);return
  }
  let target:URL
  if importing{let panel=NSOpenPanel();panel.title=L10n.text("Importar layout de WirePulse");panel.allowedContentTypes=[.data];guard panel.runModal() == .OK,let url=panel.url else{return};target=url
   let alert=NSAlert();alert.messageText="¿Confías en el origen del diseño?"
   alert.informativeText="Puede incluir widgets con código. Las comprobaciones de integridad no identifican al autor. Importar sustituye el escritorio actual."
   alert.addButton(withTitle:"Cancelar");alert.addButton(withTitle:"Importar")
   guard alert.runModal() == .alertSecondButtonReturn else{return}
  }
  else{let panel=NSSavePanel();panel.title=L10n.text("Exportar layout de WirePulse");panel.nameFieldStringValue="WirePulse-layout.wirepulse";guard panel.runModal() == .OK,let url=panel.url else{return};target=url}
  layoutTransferRunning=true
  let copy=preview(),size=NSScreen.screens.first(where:{storagePrefix=="display-"+displayKey($0)+"-"})?.frame.size ?? NSScreen.main?.frame.size ?? CGSize(width:1920,height:1080)
  DispatchQueue.global(qos:.userInitiated).async{[weak self] in defer{DispatchQueue.main.async{self?.layoutTransferRunning=false}};do{if importing{let package=try LayoutPackage.load(target);DispatchQueue.main.async{guard let self=self else{return};if package.version==1 {
     let alert=NSAlert();alert.messageText="Diseño de una versión anterior"
     alert.informativeText="Se adaptará al formato actual sin modificar el original. Algunas propiedades pueden variar."
     alert.addButton(withTitle:"Cancelar");alert.addButton(withTitle:"Importar")
     guard alert.runModal() == .alertSecondButtonReturn else{return}
    }
    if let file=package.importedCharacter{
     let ask=NSAlert();ask.messageText="¿Usar el personaje Mii incluido?"
     ask.informativeText="El archivo .ffsd sustituirá la selección actual. Necesitas tus propios datos FFLResHigh.dat."
     ask.addButton(withTitle:"Conservar el mío");ask.addButton(withTitle:"Usar el incluido")
     if ask.runModal() == .alertSecondButtonReturn{do{try LocalAvatar.select(file,"ffsd")}catch{NSAlert(error:error).runModal();return}}
    }
    package.apply(self)}}else{try LayoutPackage.export(to:target,config:copy,size:size)}}catch{DispatchQueue.main.async{NSAlert(error:L10n.error(error)).runModal()}}}
 }
}
