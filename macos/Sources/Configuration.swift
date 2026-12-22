import AppKit
import SwiftUI

struct ControlSpec: Identifiable {
 enum Kind { case toggle, slider(Double,Double,Double), color, image }
 let id: String; let title: String; let group: String; let kind: Kind
}
let spatialDefaults:[String:Double]=["gSize":1,"gX":0,"gY":0,"gTilt":12,"gSpin":0.024,"gReverse":0,"gLight":1,"gAir":1,"gAuto":1,"gShot":0,"gMin":1.25,"gMax":9,"gSpeed":1,"gMotion":1,"gDuration":26,"gBlend":10,"gMusic":0,"gBpm":0,"gView0":1,"gView1":1,"gView2":1,"gView3":1,"gView4":1,"gView5":1,"gView6":1,"gView7":1,"gView8":1,"gView9":1,"gStars":1,"gCount":40000,"gGlow":0.8,"gPoint":0.85,"gVariation":1,"gTwinkle":0,"gDepth":0.3,"gTime":0,"gHour":12,"aOn":1,"aState":0,"aStyle":0,"aMusic":1,"aGain":1,"aAmount":1,"aSpeed":1,"aFace":1,"aBlink":1,"aPhysics":1,"aRandom":1,"aYaw":0,"aFov":28,"aShader":8,"aLight":1]
let controls: [ControlSpec] = [
 .init(id:"gSize",title:"Planeta · Tamaño",group:"Gaia",kind:.slider(0.5,1.5,0.05)),
 .init(id:"gX",title:"Posición X",group:"Gaia",kind:.slider(-1,1,0.05)),
 .init(id:"gY",title:"Posición Y",group:"Gaia",kind:.slider(-1,1,0.05)),
 .init(id:"gTilt",title:"Inclinación",group:"Gaia",kind:.slider(-90,90,1)),
 .init(id:"gSpin",title:"Velocidad de rotación",group:"Gaia",kind:.slider(0,0.2,0.002)),
 .init(id:"gReverse",title:"Invertir rotación",group:"Gaia",kind:.toggle),
 .init(id:"gLight",title:"Iluminación solar",group:"Gaia",kind:.slider(0,2,0.05)),
 .init(id:"gAir",title:"Atmósfera",group:"Gaia",kind:.slider(0,2,0.05)),
 .init(id:"gAuto",title:"Cámara · Director automático",group:"Gaia",kind:.toggle),
 .init(id:"gShot",title:"Vista manual (0–9)",group:"Gaia",kind:.slider(0,9,1)),
 .init(id:"gMin",title:"Distancia mínima",group:"Gaia",kind:.slider(1.25,6,0.05)),
 .init(id:"gMax",title:"Distancia máxima",group:"Gaia",kind:.slider(2,12,0.05)),
 .init(id:"gSpeed",title:"Velocidad de cámara",group:"Gaia",kind:.slider(0,3,0.05)),
 .init(id:"gMotion",title:"Movimiento orbital",group:"Gaia",kind:.slider(0,2,0.05)),
 .init(id:"gDuration",title:"Duración por vista (s)",group:"Gaia",kind:.slider(8,90,1)),
 .init(id:"gBlend",title:"Transición (s)",group:"Gaia",kind:.slider(1,25,1)),
 .init(id:"gBpm",title:"Seguir BPM · desactivado usa golpes de audio",group:"Gaia",kind:.toggle),
 .init(id:"gMusic",title:"Cámara reactiva a la música",group:"Gaia",kind:.toggle),
 .init(id:"gView0",title:"0 · Orbital",group:"Gaia",kind:.toggle),
 .init(id:"gView1",title:"1 · Cercana",group:"Gaia",kind:.toggle),
 .init(id:"gView2",title:"2 · Horizonte",group:"Gaia",kind:.toggle),
 .init(id:"gView3",title:"3 · Polar",group:"Gaia",kind:.toggle),
 .init(id:"gView4",title:"4 · Nocturna",group:"Gaia",kind:.toggle),
 .init(id:"gView5",title:"5 · Amanecer",group:"Gaia",kind:.toggle),
 .init(id:"gView6",title:"6 · Atardecer",group:"Gaia",kind:.toggle),
 .init(id:"gView7",title:"7 · Distante",group:"Gaia",kind:.toggle),
 .init(id:"gView8",title:"8 · Inclinada",group:"Gaia",kind:.toggle),
 .init(id:"gView9",title:"9 · Lateral",group:"Gaia",kind:.toggle),
 .init(id:"gStars",title:"Espacio · Estrellas",group:"Gaia",kind:.toggle),
 .init(id:"gCount",title:"Cantidad de estrellas",group:"Gaia",kind:.slider(0,80000,1000)),
 .init(id:"gGlow",title:"Brillo estelar",group:"Gaia",kind:.slider(0,2,0.05)),
 .init(id:"gTwinkle",title:"Centelleo",group:"Gaia",kind:.toggle),
 .init(id:"gDepth",title:"Profundidad",group:"Gaia",kind:.slider(0,1,0.05)),
 .init(id:"gTint",title:"Tono de estrellas",group:"Gaia",kind:.color),
 .init(id:"gSpace",title:"Color del espacio",group:"Gaia",kind:.color),
 .init(id:"gHour",title:"Hora solar UTC",group:"Gaia",kind:.slider(0,24,0.25)),
 .init(id:"aOn",title:"Activar animaciones",group:"Avatar 3D",kind:.toggle),
 .init(id:"aState",title:"Animación",group:"Avatar 3D",kind:.slider(0,12,1)),
 .init(id:"aMusic",title:"Reacción musical",group:"Avatar 3D",kind:.toggle),
 .init(id:"aGain",title:"Sensibilidad musical",group:"Avatar 3D",kind:.slider(0,2,0.05)),
 .init(id:"aAmount",title:"Amplitud del movimiento",group:"Avatar 3D",kind:.slider(0,1.35,0.05)),
 .init(id:"aSpeed",title:"Velocidad de animación",group:"Avatar 3D",kind:.slider(0.4,1.6,0.05)),
 .init(id:"aFace",title:"Expresiones (Mii o morfos compatibles)",group:"Avatar 3D",kind:.toggle),
 .init(id:"aBlink",title:"Parpadeo (Mii o morfos compatibles)",group:"Avatar 3D",kind:.toggle),
 .init(id:"aYaw",title:"Orientación",group:"Avatar 3D",kind:.slider(-180,180,1)),
 .init(id:"aFov",title:"Perspectiva",group:"Avatar 3D",kind:.slider(16,55,1)),
 .init(id:"aShader",title:"Sombreado",group:"Avatar 3D",kind:.slider(0,8,1)),
 .init(id:"aLight",title:"Luz del avatar",group:"Avatar 3D",kind:.slider(0.2,2,0.05)),
 .init(id:"backgroundcolor",title:"Color de fondo",group:"Fondo",kind:.color),
 .init(id:"backgroundimage",title:"Imagen de fondo",group:"Fondo",kind:.image),
 .init(id:"dim",title:"Oscurecer imagen",group:"Fondo",kind:.slider(0,100,1)),
 .init(id:"sensitivity",title:"Sensibilidad",group:"Audio",kind:.slider(0,6,0.1)),
 .init(id:"bass",title:"Refuerzo de graves (20–160 Hz)",group:"Audio",kind:.slider(0,4,0.1)),
 .init(id:"gate",title:"Umbral de ruido",group:"Audio",kind:.slider(0,0.2,0.005)),
 .init(id:"smoothing",title:"Suavizado",group:"Audio",kind:.slider(0,0.98,0.01)),
 .init(id:"sphere",title:"Mostrar orbe",group:"Orbe",kind:.toggle),
 .init(id:"orboptimized",title:"Render optimizado",group:"Orbe",kind:.toggle),
 .init(id:"fullmesh",title:"Malla completa",group:"Orbe",kind:.toggle),
 .init(id:"wirecolor",title:"Color de la malla",group:"Orbe",kind:.color),
 .init(id:"radius",title:"Radio (% de altura)",group:"Orbe",kind:.slider(10,100,1)),
 .init(id:"sphereX",title:"Posición horizontal",group:"Orbe",kind:.slider(0,120,1)),
 .init(id:"sphereY",title:"Posición vertical",group:"Orbe",kind:.slider(0,140,1)),
 .init(id:"deformation",title:"Deformación por audio",group:"Orbe",kind:.slider(0,2,0.05)),
 .init(id:"pulse",title:"Pulso de graves",group:"Orbe",kind:.slider(0,0.6,0.01)),
 .init(id:"rotation",title:"Velocidad de rotación",group:"Orbe",kind:.slider(0,1,0.01)),
 .init(id:"density",title:"Densidad de malla",group:"Orbe",kind:.slider(12,72,1)),
 .init(id:"linewidth",title:"Grosor de líneas",group:"Orbe",kind:.slider(0.25,2,0.05)),
 .init(id:"glow",title:"Resplandor",group:"Orbe",kind:.slider(0,15,1)),
 .init(id:"opacity",title:"Opacidad de malla",group:"Orbe",kind:.slider(0.1,1,0.05)),
 .init(id:"spectrum",title:"Mostrar espectro",group:"Espectro",kind:.toggle),
 .init(id:"spectrumX",title:"Posición horizontal",group:"Espectro",kind:.slider(0,90,1)),
 .init(id:"spectrumY",title:"Posición vertical",group:"Espectro",kind:.slider(0,80,1)),
 .init(id:"spectrumHeight",title:"Altura",group:"Espectro",kind:.slider(10,90,1)),
 .init(id:"spectrumWidth",title:"Anchura máxima",group:"Espectro",kind:.slider(3,40,1)),
 .init(id:"segmented",title:"LED segmentados",group:"Espectro",kind:.toggle),
 .init(id:"card",title:"Mostrar tarjeta musical",group:"Tarjeta",kind:.toggle),
 .init(id:"hideidle",title:"Ocultar sin canción",group:"Tarjeta",kind:.toggle),
 .init(id:"cardX",title:"Posición horizontal",group:"Tarjeta",kind:.slider(0,90,0.1)),
 .init(id:"cardY",title:"Margen inferior",group:"Tarjeta",kind:.slider(0,90,0.1)),
 .init(id:"cardscale",title:"Escala",group:"Tarjeta",kind:.slider(0.5,1.5,0.05)),
 .init(id:"accent",title:"Color del progreso",group:"Tarjeta",kind:.color),
 .init(id:"unlimitedfps",title:"Usar frecuencia de la pantalla",group:"Rendimiento",kind:.toggle),
 .init(id:"fps",title:"Límite de FPS",group:"Rendimiento",kind:.slider(15,360,1)),
 .init(id:"pausefullscreen",title:"Pausar con una app a pantalla completa",group:"Rendimiento",kind:.toggle),
 .init(id:"pausemaximized",title:"Pausar con una ventana maximizada",group:"Rendimiento",kind:.toggle),
 .init(id:"quality",title:"Resolución de dibujo",group:"Rendimiento",kind:.slider(0.5,1.5,0.25)),
 .init(id:"bgshow",title:"Mostrar fondo animado",group:"Fondo animado",kind:.toggle),
 .init(id:"bgcollision",title:"Colisiones entre gatos",group:"Fondo animado",kind:.toggle),
 .init(id:"bgreact",title:"Activar aceleración rítmica",group:"Fondo animado",kind:.toggle),
 .init(id:"bgbase",title:"Color de fondo",group:"Fondo animado",kind:.color),
 .init(id:"bgcolor",title:"Color del material",group:"Fondo animado",kind:.color),
 .init(id:"bgopacity",title:"Opacidad",group:"Fondo animado",kind:.slider(0.05,1,0.05)),
 .init(id:"bgsize",title:"Tamaño de partículas",group:"Fondo animado",kind:.slider(0.5,4,0.1)),
 .init(id:"bgspin",title:"Giro individual",group:"Fondo animado",kind:.slider(0,2,0.05)),
 .init(id:"bgwave",title:"Ondulación",group:"Fondo animado",kind:.slider(0,3,0.05)),
 .init(id:"bgcurtain",title:"Intensidad de Aurora",group:"Fondo animado",kind:.slider(0.1,3,0.05)),
 .init(id:"bgdensity",title:"Cantidad de estrellas",group:"Fondo animado",kind:.slider(10,400,10)),
 .init(id:"bgspacing",title:"Separación de la malla",group:"Fondo animado",kind:.slider(40,240,5)),
 .init(id:"bgline",title:"Grosor del material",group:"Fondo animado",kind:.slider(0.25,3,0.05)),
 .init(id:"bgspeed",title:"Velocidad base",group:"Fondo animado",kind:.slider(0,150,1)),
 .init(id:"bgdirection",title:"Dirección: 0 derecha, 90 abajo",group:"Fondo animado",kind:.slider(0,359,1)),
 .init(id:"bgbpm",title:"Seguir BPM · desactivado usa golpes de audio",group:"Fondo animado",kind:.toggle),
 .init(id:"bgboost",title:"Intensidad de la aceleración",group:"Fondo animado",kind:.slider(0,8,0.1)),
 .init(id:"clockshow",title:"Mostrar reloj",group:"Reloj",kind:.toggle),
 .init(id:"clockseconds",title:"Mostrar segundos",group:"Reloj",kind:.toggle),
 .init(id:"clockblink",title:"Parpadear los dos puntos",group:"Reloj",kind:.toggle),
 .init(id:"clock24",title:"Formato de 24 horas",group:"Reloj",kind:.toggle),
 .init(id:"clockcolor",title:"Color del reloj",group:"Reloj",kind:.color),
 .init(id:"clocksize",title:"Tamaño de fuente",group:"Reloj",kind:.slider(14,160,1)),
 .init(id:"clockX",title:"Posición horizontal",group:"Reloj",kind:.slider(0,100,1)),
 .init(id:"clockY",title:"Posición vertical",group:"Reloj",kind:.slider(0,100,1))
]
final class Configuration: ObservableObject {
 var spectrumFlipX = false, spectrumFlipY = false
 var visualAudioChannel = "both"
 var minimalSpectrumColor: String?
 let persistent:Bool
 var sharing=false
 var designTitle:String{
  get{
   if let title=UserDefaults.standard.string(forKey:storagePrefix+"designTitle"){return title}
   guard let old=UserDefaults.standard.string(forKey:storagePrefix+"activeDesign"),let id=UUID(uuidString:old) else{return ""}
   let url=FileManager.default.urls(for:.applicationSupportDirectory,in:.userDomainMask)[0].appendingPathComponent("WirePulse/Designs/"+id.uuidString+".json")
   guard let data=try? Data(contentsOf:url),let info=try? JSONSerialization.jsonObject(with:data) as? [String:Any] else{return ""}
   return info["name"] as? String ?? ""
  }
  set{if persistent{UserDefaults.standard.set(newValue,forKey:storagePrefix+"designTitle")}}
 }

 let storagePrefix:String
 @Published var independentDisplays:Bool { didSet{if persistent{UserDefaults.standard.set(independentDisplays,forKey:"independentDisplays")} }}
 static let defaults: [String:Double] = ["dim":0,"sensitivity":0.7,"bass":1.2,"gate":0.015,"smoothing":0.5,"sphere":1,"orboptimized":1,"fullmesh":1,"radius":55,"sphereX":97,"sphereY":123,"deformation":1,"pulse":0.2,"rotation":0.5,"density":42,"linewidth":0.65,"glow":6,"opacity":1,"spectrum":1,"spectrumX":0,"spectrumY":0,"spectrumHeight":100,"spectrumWidth":15,"segmented":1,"card":1,"hideidle":0,"cardX":0.8,"cardY":1.3,"cardscale":0.75,"unlimitedfps":0,"fps":60,"pausefullscreen":1,"pausemaximized":1,"quality":1,"bgshow":1,"bgcollision":0,"bgreact":1,"bgbpm":0,"bgstyle":0,"bgopacity":0.3,"bgsize":1,"bgspin":0,"bgwave":1,"bgcurtain":1,"bgdensity":120,"bgspacing":100,"bgline":0.65,"bgspeed":20,"bgdirection":135,"bgboost":3,"clockshow":1,"clock24":1,"clockseconds":0,"clockblink":0,"clocksize":48,"clockX":50,"clockY":82]
 @Published var values: [String:Double] { didSet { if persistent{UserDefaults.standard.set(values,forKey:storagePrefix+"values") } }}
 @Published var gradients:[String:GradientSpec]{didSet{if persistent,let data=try? JSONEncoder().encode(gradients){UserDefaults.standard.set(data,forKey:storagePrefix+"gradients")}}}
 @Published var colors: [String:String] { didSet { if persistent{UserDefaults.standard.set(colors,forKey:storagePrefix+"colors") } }}
 @Published var backgroundPath: String { didSet { if persistent{UserDefaults.standard.set(backgroundPath,forKey:storagePrefix+"backgroundPath") } }}
 @Published var mediaSource: String { didSet { if persistent{UserDefaults.standard.set(mediaSource,forKey:"mediaSource") } }}
 @Published var topCentered:Bool { didSet{if persistent{UserDefaults.standard.set(topCentered,forKey:storagePrefix+"topCentered")} }}
 @Published var topMargin:Double { didSet{if persistent{UserDefaults.standard.set(topMargin,forKey:storagePrefix+"topMargin")} }}
 @Published var ciderURL:String { didSet{if persistent{UserDefaults.standard.set(ciderURL,forKey:"ciderURL")} }}
 @Published var ciderToken:String { didSet{if persistent{CiderReader.saveToken(ciderToken)}} }
 @Published var clockFont:String {didSet{if persistent{UserDefaults.standard.set(clockFont,forKey:storagePrefix+"clockFont")}}}
 @Published var renderProfile:String {didSet{if persistent{UserDefaults.standard.set(renderProfile,forKey:storagePrefix+"renderProfile")}}}
 @Published var layoutTransferRunning=false
 @Published var paused = false
 @Published var scene:SceneDocument? {didSet{if persistent{if let scene=scene,let data=try? JSONEncoder().encode(scene){UserDefaults.standard.set(data,forKey:storagePrefix+"scene")}else{UserDefaults.standard.removeObject(forKey:storagePrefix+"scene")}}}}
 @Published var editorSnap:Bool {didSet{if persistent{UserDefaults.standard.set(editorSnap,forKey:storagePrefix+"editorSnap")}}}
 init(profile:String="",template:Configuration?=nil,persistent:Bool=true,installDefaultScene:Bool=false) {
  self.persistent=persistent
  renderProfile=UserDefaults.standard.string(forKey:(profile.isEmpty ? "":"display-"+profile+"-")+"renderProfile") ?? template?.renderProfile ?? "Automático"
  storagePrefix=profile.isEmpty ? "":"display-"+profile+"-"
  scene=UserDefaults.standard.data(forKey:storagePrefix+"scene").flatMap{try? JSONDecoder().decode(SceneDocument.self,from:$0)} ?? template?.scene
  editorSnap=UserDefaults.standard.object(forKey:storagePrefix+"editorSnap") as? Bool ?? template?.editorSnap ?? true
  clockFont=UserDefaults.standard.string(forKey:storagePrefix+"clockFont") ?? template?.clockFont ?? "System"
  independentDisplays=UserDefaults.standard.bool(forKey:"independentDisplays")
  topCentered=UserDefaults.standard.object(forKey:storagePrefix+"topCentered") as? Bool ?? template?.topCentered ?? true
  topMargin=UserDefaults.standard.object(forKey:storagePrefix+"topMargin") as? Double ?? template?.topMargin ?? 4.8
  ciderURL=UserDefaults.standard.string(forKey:"ciderURL") ?? "http://127.0.0.1:10767"
  ciderToken = (persistent ? nil : template?.ciderToken) ?? CiderReader.loadToken()
  values = (template?.values ?? Self.defaults).merging(UserDefaults.standard.dictionary(forKey:storagePrefix+"values") as? [String:Double] ?? [:]) { _,new in new }
  gradients=UserDefaults.standard.data(forKey:storagePrefix+"gradients").flatMap{try? JSONDecoder().decode([String:GradientSpec].self,from:$0)} ?? template?.gradients ?? [:]
  colors = (template?.colors ?? ["backgroundcolor":"#000000","wirecolor":"#ff143c","accent":"#b226bf","bgcolor":"#ff143c","clockcolor":"#ffffff"]).merging(UserDefaults.standard.dictionary(forKey:storagePrefix+"colors") as? [String:String] ?? [:]) { _,new in new }
  backgroundPath = UserDefaults.standard.string(forKey:storagePrefix+"backgroundPath") ?? template?.backgroundPath ?? ""
  mediaSource = UserDefaults.standard.string(forKey:"mediaSource") ?? "Automático"
  if installDefaultScene,scene==nil,UserDefaults.standard.object(forKey:storagePrefix+"values")==nil,
     let defaults=SceneDocument.createDefault() {
   scene=defaults
   if persistent,let data=try? JSONEncoder().encode(defaults) {
    UserDefaults.standard.set(data,forKey:storagePrefix+"scene")
   }
  }
  if persistent && profile.isEmpty && UserDefaults.standard.integer(forKey:"desktopPresetRevision")<2 {
   values["spectrumX"]=0;values["spectrumY"]=0;values["spectrumHeight"]=100;colors["backgroundcolor"]="#000000"
   UserDefaults.standard.set(values,forKey:storagePrefix+"values");UserDefaults.standard.set(colors,forKey:storagePrefix+"colors");UserDefaults.standard.set(2,forKey:"desktopPresetRevision")
  }
 }
 func preview()->Configuration{let copy=Configuration(profile:UUID().uuidString,template:self,persistent:false);copy.copyLayout(from:self);return copy}
 var hasSaved:Bool{UserDefaults.standard.object(forKey:storagePrefix+"values") != nil}
 func copyLayout(from other:Configuration){renderProfile=other.renderProfile;scene=other.scene;editorSnap=other.editorSnap;values=other.values;colors=other.colors;gradients=other.gradients;backgroundPath=other.backgroundPath;topCentered=other.topCentered;topMargin=other.topMargin;clockFont=other.clockFont}
 func n(_ key:String)->Double { values[key] ?? Self.defaults[key] ?? 0 }
 func on(_ key:String)->Bool { n(key)>0.5 }
 func gradient(_ key:String)->GradientSpec{gradients[key] ?? GradientSpec()}
 func paint(_ key:String)->AnyShapeStyle{gradient(key).shape(color(key))}
 func color(_ key:String)->NSColor { NSColor(hex:colors[key] ?? "#ffffff") }
 func reset() { designTitle="";scene=SceneDocument.createDefault();gradients=[:]; values=Self.defaults; colors=["backgroundcolor":"#000000","wirecolor":"#ff143c","accent":"#b226bf","bgcolor":"#ff143c","clockcolor":"#ffffff"];backgroundPath="";clockFont="System";topCentered=true;topMargin=4.8 }
 func chooseImage() {
  let panel=NSOpenPanel();panel.allowedContentTypes=[.image,.movie];panel.canChooseDirectories=false
  guard panel.runModal() == .OK,let url=panel.url else{return}
  do {let folder=FileManager.default.urls(for:.applicationSupportDirectory,in:.userDomainMask)[0].appendingPathComponent("WirePulse",isDirectory:true);try FileManager.default.createDirectory(at:folder,withIntermediateDirectories:true)
   let target=folder.appendingPathComponent("background-"+UUID().uuidString+"."+url.pathExtension);if FileManager.default.fileExists(atPath:target.path){try FileManager.default.removeItem(at:target)};try FileManager.default.copyItem(at:url,to:target);backgroundPath=target.path
  }catch{NSAlert(error:L10n.error(error)).runModal()}
 }
}
extension NSColor {
 convenience init(hex:String) { let text=hex.trimmingCharacters(in:CharacterSet(charactersIn:"#")),v=UInt32(text,radix:16) ?? 0;self.init(srgbRed:Double((v>>16)&255)/255,green:Double((v>>8)&255)/255,blue:Double(v&255)/255,alpha:text.count==8 ? Double((v>>24)&255)/255:1) }
 var rgba: SIMD4<Float> {let c=usingColorSpace(.deviceRGB) ?? self;return SIMD4(Float(c.redComponent),Float(c.greenComponent),Float(c.blueComponent),Float(c.alphaComponent))}
 var hex: String {let c=usingColorSpace(.deviceRGB) ?? self;return c.alphaComponent<0.999 ? String(format:"#%02x%02x%02x%02x",Int(c.alphaComponent*255),Int(c.redComponent*255),Int(c.greenComponent*255),Int(c.blueComponent*255)):String(format:"#%02x%02x%02x",Int(c.redComponent*255),Int(c.greenComponent*255),Int(c.blueComponent*255))}
}
