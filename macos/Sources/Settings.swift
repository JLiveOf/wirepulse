import AppKit
import UniformTypeIdentifiers
import SwiftUI
import ServiceManagement

private struct SupportCredits:Decodable {
 let supportUrl:URL
 let supporters:[String]
 let supportersUrl:URL?
 private struct SupportersResponse:Decodable{let supporters:[String]}

 func readSupporters() async -> [String] {
  guard ProcessInfo.processInfo.environment["WIREPULSE_DISABLE_CREDITS"] != "1" else{return []}
  guard let url=supportersUrl,url.scheme=="https" else{return supporters}
  do{
   let (bytes,response)=try await URLSession.shared.bytes(for:URLRequest(url:url,timeoutInterval:4))
   guard let http=response as? HTTPURLResponse,http.statusCode==200,http.url==url else{return supporters}
   var data=Data()
   for try await byte in bytes{
    guard data.count<65_536 else{return supporters}
    data.append(byte)
   }
   return Array(try JSONDecoder().decode(SupportersResponse.self,from:data).supporters
    .filter{!$0.trimmingCharacters(in:.whitespacesAndNewlines).isEmpty && $0.utf16.count<=80}.prefix(500))
  }catch{return supporters}
 }
 static let current:Self?={
  guard let file=Bundle.main.url(forResource:"supporters",withExtension:"json"),let data=try? Data(contentsOf:file) else{return nil}
  return try? JSONDecoder().decode(Self.self,from:data)
 }()
}

struct SettingsView:View {
 @ObservedObject var config:Configuration;@ObservedObject var audio:SystemAudio;@ObservedObject var media:NowPlaying
 @ObservedObject var startup:StartupManager
 var playback:Configuration?=nil
 var safeMode=false
 var edit:(Configuration)->Void = {_ in}
 var tutorial:(Configuration)->Void = {_ in}
 @AppStorage("lrclibAppID") private var lrclibAppID=""
 @State var selected="Audio"
 @State private var resetAction: String?
 @State private var supportersExpanded=false
 @State private var publicSupporters:[String]?
 private let danger = "Zona de peligro"
 private let all = "Restablecer todos los ajustes"
 private let complete = "Restablecimiento completo"
 private let fullResetMessage = "Se borrarán los ajustes, los diseños de todas las pantallas y los archivos importados en WirePulse. La app se reiniciará con la configuración inicial."
 @State var languagePreference=L10n.preference
 @AppStorage("showSplashOnStartup") var showSplashOnStartup=false
 var groups:[String] {["Audio","Conexiones de terceros","Rendimiento","Estadísticas técnicas","Inicio",danger]}
 private func supportLabel(_ title:String,asset:String)->some View {
  Label {
   Text(L10n.text(title))
  } icon: {
   if let file=Bundle.main.url(forResource:"support-"+asset,withExtension:"png"),
      let icon=NSImage(contentsOf:file){
    Image(nsImage:icon).resizable().scaledToFit().frame(width:16,height:16)
   }
  }
 }
 var body:some View{
  NavigationSplitView{
   List(groups,id:\.self,selection:$selected){group in Label(L10n.text(group),systemImage:["Audio":"waveform","Fondo":"photo","Fondo animado":"sparkles","Reloj":"clock","Orbe":"globe","Espectro":"chart.bar","Tarjeta":"music.note","Rendimiento":"speedometer","Estadísticas técnicas":"chart.bar.xaxis","Inicio":"power","Conexiones de terceros":"link","Zona de peligro":"exclamationmark.triangle"][group] ?? "gear").tag(group)}.onChange(of:groups){_,items in if !items.contains(selected){selected="Audio"}}.navigationTitle(L10n.text("WirePulse · Hibiki Prototype 014")).navigationSplitViewColumnWidth(225)
    .safeAreaInset(edge:.bottom,spacing:0){
     VStack(alignment:.leading,spacing:8){
      if let credits=SupportCredits.current{
       if let root=Bundle.main.resourceURL?.appendingPathComponent("Legal"),FileManager.default.fileExists(atPath:root.path){
        Button{LegalReader.show(root)}label:{Label(L10n.text("Privacidad y licencias"),systemImage:"checkmark.shield")}
       }
       Link(destination:credits.supportUrl){
        supportLabel("Apoyar en Ko-fi",asset:"kofi")
       }
      }
      Button{
       NotificationCenter.default.post(name:Notification.Name("WirePulse.reportBug"),object:nil)
      }label:{
       supportLabel("Reportar un error en GitHub",asset:"github")
      }.buttonStyle(.plain)
     }.padding(12).frame(maxWidth:.infinity,alignment:.leading)
      .background(.bar)
    }
  } detail: {
   Form{

    if selected=="Inicio"{Section(L10n.text("Bienvenida")){Button(L10n.text("Guía de personalización")){tutorial(config)}.disabled(safeMode);Button(L10n.text("¿Qué hay de nuevo?")){NotificationCenter.default.post(name:Notification.Name("WirePulse.showNews"),object:nil)}.disabled(safeMode);Toggle(L10n.text("Mostrar la splash en cada inicio"),isOn:$showSplashOnStartup)};UpdateSettingsView();Section(L10n.text("Inicio de sesión")){Picker(L10n.text("Idioma"),selection:$languagePreference){Text(L10n.text("Idioma del sistema")).tag("system");Text("Español").tag("es");Text("English").tag("en")}.onChange(of:languagePreference){_,value in L10n.setPreference(value)};Text(L10n.text("Reinicia WirePulse para aplicar el idioma.")).font(.caption);Toggle(L10n.text("Abrir WirePulse al iniciar sesión"),isOn:Binding(get:{startup.enabled},set:{startup.setEnabled($0)}));Text(L10n.text(startup.note)).font(.caption).foregroundStyle(.secondary);Button(L10n.text("Gestionar ítems de inicio")){SMAppService.openSystemSettingsLoginItems()}}}
    if selected=="Fondo animado" && config.scene==nil{Section(L10n.text("Material")){Picker(L10n.text("Tipo"),selection:Binding(get:{Int(config.n("bgstyle"))},set:{config.values["bgstyle"]=Double($0)})){Text(L10n.text("Estrellas")).tag(0);Text(L10n.text("Malla")).tag(1);Text("Neko Rain").tag(2);Text("Aurora").tag(3)};TimelineView(.periodic(from:.now,by:1)){_ in let snapshot=audio.analyzer.snapshot(),ciderBpm=media.tempoBpm,bpm=ciderBpm>0 ? ciderBpm:(snapshot.age<2 ? snapshot.bpm:0);Text(L10n.text(bpm>0 ? "\(Int(bpm.rounded())) BPM"+(ciderBpm>0 ? " · Cider":" estimados"):"Esperando un ritmo estable")).font(.caption).foregroundStyle(.secondary)};Text(L10n.text("Sin sonido mantiene la velocidad base. Los beats aceleran el desplazamiento; los BPM se estiman a partir del audio.")).font(.caption).foregroundStyle(.secondary)}}
    if selected=="Reloj" && config.scene==nil{Section(L10n.text("Fuente")){Picker(L10n.text("Fuente del reloj"),selection:$config.clockFont){Text(L10n.text("Sistema")).tag("System");ForEach(EditorChrome.fonts,id:\.self){font in Text(font).tag(font)}}}}
    if selected=="Audio"{
     Section(L10n.text("Audio del sistema")){
      Toggle(L10n.text("Priorizar los BPM de Cider cuando estén disponibles"),isOn:$media.useCiderBpm)
      Toggle(L10n.text("Estimar BPM con Centurion"),isOn:$audio.estimateBpm)
      Toggle("El avatar y los fondos reaccionan a lo que ves",isOn:$media.smartReactions)
      Toggle(L10n.text("Detectar golpes solo en los graves"),isOn:$audio.bassPulses)
      Toggle(L10n.text("Usar BPM en destellos y otros efectos"),isOn:$audio.tempoPulses)
      Text(L10n.text("Elige el ritmo de cada fondo en el editor. Sin BPM fiables se usan los golpes del audio.")).font(.caption).foregroundStyle(.secondary)
      Toggle(L10n.text("Centrar la escucha en la app de música"),isOn:$audio.focusMusic)
      TimelineView(.periodic(from:.now,by:0.5)){_ in
       Text(musicReport(audio,media)).font(.caption).foregroundStyle(.secondary).textSelection(.enabled)
      }


      Text(L10n.text(audio.status)).textSelection(.enabled)
      TimelineView(.periodic(from:.now,by:1)){_ in let s=audio.analyzer.snapshot();Text(L10n.text("64 bandas · FFT \(s.fftSize) · \(String(format:"%.2f",s.binWidthHz)) Hz/bin")).font(.caption).foregroundStyle(.secondary)}
      Text(L10n.text("El límite superior es la mitad del muestreo capturado (Nyquist). No cambia la calidad de reproducción ni aumenta la resolución del archivo lossless.")).font(.caption).foregroundStyle(.secondary)
      Text(L10n.text("Analiza el sonido que reproducen las aplicaciones, en memoria. No usa el micrófono ni guarda grabaciones.")).font(.caption).foregroundStyle(.secondary)
      HStack{Button(L10n.text(audio.running ? "Detener captura":audio.starting ? "Cancelar inicio":"Activar audio del sistema")){if audio.running || audio.starting{audio.stop()}else{audio.start()}}.disabled(safeMode);Button(L10n.text("Permisos de audio")){NSWorkspace.shared.open(URL(string:"x-apple.systempreferences:com.apple.preference.security?Privacy_AudioCapture")!)}}
      DisplayFrames(active:audio.running){_ in
        let snapshot=audio.analyzer.snapshot()
        let fresh=audio.running && snapshot.age<0.4
        Canvas{context,size in
          let stride=(size.width+2)/64
          for i in 0..<64 {
            let height=max(2,min(size.height,fresh ? CGFloat(snapshot.bands[i])*52:2))
            let rect=CGRect(x:CGFloat(i)*stride,y:size.height-height,width:max(0,stride-2),height:height)
            context.fill(Path(roundedRect:rect,cornerRadius:1),with:.color(Color.accentColor.opacity(fresh ? 0.85:0.2)))
          }
        }.frame(height:54).accessibilityLabel(L10n.text("Nivel del audio capturado"))
      }
     }
    }
    if selected=="Conexiones de terceros"{AvatarSettings(config:config)}
    if selected=="Conexiones de terceros" && SyphonOutput.available && !safeMode { SyphonSettingsView() }
    if selected=="Conexiones de terceros"{Section(L10n.text("Canción actual")){

     TextField(L10n.text("Dirección local de Cider"),text:Binding(get:{(playback ?? config).ciderURL},set:{(playback ?? config).ciderURL=$0}))
     SecureField("Token de la API de Cider",text:Binding(get:{(playback ?? config).ciderToken},set:{(playback ?? config).ciderToken=$0}))
     Text(L10n.text(SceneLyricsView.tokenInstructions)).font(.caption).foregroundStyle(.secondary)
     TextField(L10n.text("ID de aplicación de LRCLIB (opcional)"),text:$lrclibAppID)
     Text(L10n.text("LRCLIB funciona sin clave. Consulta su documentación para registrar un ID de cliente opcional.")).font(.caption).foregroundStyle(.secondary)
     Link("LRCLIB",destination:URL(string:"https://lrclib.net/docs")!)
     Text(L10n.text(media.note)).font(.caption).foregroundStyle(.secondary)
     Text(L10n.text(media.artworkState)).font(.caption).foregroundStyle(.secondary)
     Text(L10n.text("Automático prioriza Apple Music o Spotify en reproducción. Para audio de navegador identifica YouTube y otros servicios a partir de la pestaña activa; con varias pestañas o sin permiso, la identificación puede limitarse al navegador.")).font(.caption).foregroundStyle(.secondary)
     Text(L10n.text("Esta opción solicita permiso de Automatización para consultar canción, portada y progreso. El análisis del sonido funciona con todas las aplicaciones, independientemente de esta selección.")).font(.caption).foregroundStyle(.secondary)
    }}
    let available=controls.filter{$0.group==selected && !SceneDocument.layoutKeys.contains($0.id) && (config.scene==nil || ["Audio","Fondo","Rendimiento"].contains(selected))}
    if !available.isEmpty {Section(L10n.text(selected)){ForEach(available){spec in row(spec)}}}
    if selected=="Estadísticas técnicas"{MacTechnicalStatistics()}
    if selected=="Rendimiento"{Section{
     Picker(L10n.text("Perfil de rendimiento"),selection:$config.renderProfile){Text(L10n.text("Automático")).tag("Automático");Text(L10n.text("Calidad")).tag("Calidad");Text(L10n.text("Ligero")).tag("Ligero")}
     Text(L10n.text("Ligero limita el detalle, elimina el resplandor y utiliza hasta 60 FPS.")).font(.caption).foregroundStyle(.secondary)
     Toggle(L10n.text("Pausar la animación"),isOn:$config.paused)
     Text(L10n.text("Se detiene durante el reposo o el bloqueo de sesión. La frecuencia máxima respeta la de cada pantalla.")).font(.caption).foregroundStyle(.secondary)
    }}
    if selected == danger {
     Section(L10n.text("Ajustes")) {
      Text(L10n.text("Se restablecerán todos los ajustes. Los diseños y archivos se conservan.")).foregroundStyle(.secondary)
      Button(L10n.text(all)) { resetAction=all }
     }
     Section(L10n.text("Elimina los datos de WirePulse")) {
      Text(L10n.text(fullResetMessage)).foregroundStyle(.secondary)
      Button(L10n.text(complete),role:.destructive) { resetAction=complete }
        .buttonStyle(.borderedProminent).tint(.red)
     }
    } else {
     Section {
      Button(L10n.text("Restablecer ajustes")) { resetAction=selected }
     }
    }
    if selected=="Inicio",let credits=SupportCredits.current{
     Section(L10n.text("Apoyo")){
      DisclosureGroup(L10n.text("Quiénes han apoyado en Ko-fi"),isExpanded:$supportersExpanded){
       let names=publicSupporters ?? credits.supporters
       if names.isEmpty{Text(L10n.text("Aún no hay agradecimientos públicos.")).foregroundStyle(.secondary)}
       else{ForEach(names.indices,id:\.self){index in Text(verbatim:names[index])}}
      }.task(id:supportersExpanded){
       guard supportersExpanded else{return}
       let names=await credits.readSupporters()
       if !Task.isCancelled{publicSupporters=names}
      }
     }
    }
   }.formStyle(.grouped).navigationTitle(L10n.text(selected))
    .safeAreaInset(edge:.bottom,spacing:0){
     Text(verbatim:"WirePulse "+UpdateManager.installed)
      .font(.caption).foregroundStyle(.secondary)
      .frame(maxWidth:.infinity,alignment:.trailing)
      .padding(.horizontal,16).padding(.vertical,7).background(.bar)
    }
    .alert(L10n.text(resetAction == complete ? "¿Restablecer WirePulse por completo?" : resetAction == all ? all : "Restablecer ajustes"),
           isPresented:Binding(get:{resetAction != nil},set:{if !$0 {resetAction=nil}}),presenting:resetAction) { action in
     Button(L10n.text(action == complete ? complete : "Restablecer"),role:action == complete ? .destructive : nil) {
      NotificationCenter.default.post(name:Notification.Name("WirePulse.resetSettings"),object:action,
                                      userInfo:["complete":action == complete,"all":action == all])
     }
     Button(L10n.text("Cancelar"),role:.cancel){}
    } message:{action in
     Text(L10n.text(action == complete ? fullResetMessage : action == all ? "Se restablecerán todos los ajustes. Los diseños y archivos se conservan." : "Se restablecerán los ajustes de esta página."))
    }
  }.frame(minWidth:760,minHeight:620)
 }
 @ViewBuilder private func row(_ spec:ControlSpec)->some View{
  switch spec.kind{
  case .toggle:Toggle(L10n.text(spec.title),isOn:Binding(get:{config.on(spec.id)},set:{config.values[spec.id]=$0 ? 1:0}))
  case let .slider(lo,hi,step):VStack(alignment:.leading){HStack{Text(L10n.text(spec.title));Spacer();Text(String(format:step<0.01 ? "%.3f":step<1 ? "%.2f":"%.0f",config.n(spec.id))).foregroundStyle(.secondary).monospacedDigit()};HapticSlider(value:Binding(get:{config.n(spec.id)},set:{config.values[spec.id]=$0}),in:lo...hi,step:step)}
  case .color:ColorPropertyView(title:spec.title,color:Binding(get:{config.colors[spec.id] ?? "#ffffff"},set:{config.colors[spec.id]=$0}),gradient:Binding(get:{config.gradient(spec.id)},set:{config.gradients[spec.id]=$0}),supportsOpacity:false)
  case .image:HStack{Text(L10n.text(spec.title));Spacer();Button(L10n.text("Elegir…")){config.chooseImage()};if !config.backgroundPath.isEmpty{Button(L10n.text("Quitar")){config.backgroundPath=""}}}
  }
 }
}

func displayKey(_ screen:NSScreen)->String{let id=(screen.deviceDescription[NSDeviceDescriptionKey("NSScreenNumber")] as? NSNumber)?.uint32Value ?? 0;if let uuid=CGDisplayCreateUUIDFromDisplayID(id)?.takeRetainedValue(){return CFUUIDCreateString(nil,uuid) as String};return String(id)}
struct DisplaySettingsView:View{
 @ObservedObject var root:Configuration;@ObservedObject var audio:SystemAudio;@ObservedObject var media:NowPlaying;let profiles:[String:Configuration];@ObservedObject var startup:StartupManager
 var safeMode=false
 var edit:(Configuration)->Void = {_ in}
 var tutorial:(Configuration)->Void = {_ in}
 @State private var selected=""
 let editDisplay:(Configuration,String)->Void
 var activeConfig:Configuration{root.independentDisplays ? (profiles[selected] ?? profiles[NSScreen.screens.first.map{displayKey($0)} ?? ""] ?? root):root}
 private func changeDisplayLayoutMode(_ independent:Bool) {
  guard root.independentDisplays != independent, let primary=NSScreen.screens.first else{return}
  guard !NSApp.windows.contains(where:{$0 is SceneEditorWindow && $0.isVisible}) else {
   let alert=NSAlert()
   alert.messageText=L10n.text("Guarda o cancela el editor antes de cambiar el modo de pantallas.")
   alert.runModal()
   return
  }
  let alert=NSAlert()
  alert.messageText=L10n.text("Diseño de las pantallas")
  alert.informativeText=L10n.text(independent ? "Elige cómo iniciar las pantallas secundarias. Se guardará una copia de los diseños actuales." : "Usar el diseño de la pantalla seleccionada en todas las pantallas. Se guardará una copia de los diseños actuales.")
  alert.addButton(withTitle:L10n.text(independent ? "Copiar diseño" : "Usar diseño seleccionado"))
  if independent{alert.addButton(withTitle:L10n.text("Empezar vacías"))}
  let cancel=alert.addButton(withTitle:L10n.text("Cancelar"))
  cancel.keyEquivalent="\u{1b}"
  let choice=alert.runModal()
  guard choice == .alertFirstButtonReturn || (independent && choice == .alertSecondButtonReturn) else{return}
  do {
   let folder=try FileManager.default.url(for:.applicationSupportDirectory,in:.userDomainMask,appropriateFor:nil,create:true)
    .appendingPathComponent("WirePulse/LayoutBackups/\(UUID().uuidString)",isDirectory:true)
   try FileManager.default.createDirectory(at:folder,withIntermediateDirectories:true)
   try LayoutPackage.export(to:folder.appendingPathComponent("shared.wirepulse"),config:root,size:primary.frame.size)
   for (index,screen) in NSScreen.screens.enumerated(){
    guard let profile=profiles[displayKey(screen)] else{continue}
    try LayoutPackage.export(to:folder.appendingPathComponent("display-\(index+1).wirepulse"),config:profile,size:screen.frame.size)
   }
   if independent {
    for screen in NSScreen.screens {
     guard let profile=profiles[displayKey(screen)] else{continue}
     profile.copyLayout(from:root)
     if screen != primary && choice == .alertSecondButtonReturn {
      var background=SceneDocument.make("background",root,screen.frame.size)
      background.backgroundMode="desktop"
      background.asset=""
      profile.backgroundPath=""
      profile.scene=SceneDocument(items:[background])
     }
    }
   } else { root.copyLayout(from:activeConfig) }
   root.independentDisplays=independent
  } catch { NSAlert(error:L10n.error(error)).runModal() }
 }
 var body:some View{VStack(spacing:0){VStack{HStack{Toggle(L10n.text("Ajustar cada pantalla por separado"),isOn:Binding(get:{root.independentDisplays},set:changeDisplayLayoutMode));Spacer();Button(L10n.text("Editar escritorio…")){editDisplay(activeConfig,selected)}.disabled(safeMode);Button(L10n.text("Importar layout…")){activeConfig.transferLayout(importing:true)};Button(L10n.text("Exportar layout…")){activeConfig.transferLayout(importing:false)}}.disabled(activeConfig.layoutTransferRunning);if NSScreen.screens.count>1{Picker(L10n.text("Pantalla"),selection:$selected){ForEach(NSScreen.screens,id:\.self){screen in Text(screen.localizedName).tag(displayKey(screen))}}.frame(maxWidth:300)}}.padding();Divider();SettingsView(config:activeConfig,audio:audio,media:media,startup:startup,playback:root,safeMode:safeMode,edit:edit,tutorial:tutorial)}.frame(minWidth:820,minHeight:700).onAppear{if selected.isEmpty{selected=NSScreen.screens.first.map{displayKey($0)} ?? ""}}}
}

private func musicReport(_ audio:SystemAudio,_ media:NowPlaying)->String{
 let frame=audio.analyzer.snapshot(),analysis=audio.analyzer.analysis
 var rows=[String]()
 if media.tempoBpm>0{
  rows.append(String(format:"%.1f BPM · Cider",media.tempoBpm))
 }else if frame.age<0.5 && analysis.rms>0 && frame.bpm>0 && frame.beatConfidence>=0.45{
  rows.append(L10n.text("BPM estimados")+String(format:"   %.1f · ",frame.bpm)+L10n.text("Confianza del ritmo")+String(format:" %.0f%%",frame.beatConfidence*100))
 }
 if media.useCiderBpm && media.tempoBpm==0{rows.append(L10n.text(media.currentCiderSong ? "Cider no indica los BPM de esta canción" : "Esperando reproducción en Cider"))}
 if !media.musicalKey.isEmpty{rows.append(L10n.text("Tonalidad de Cider")+"   "+media.musicalKey)}
 if frame.age<0.5{rows.append(analysis.description)}
 return rows.joined(separator:"\n")
}

private struct AvatarSettings:View {
 @ObservedObject var config:Configuration
 @State private var enabled=LocalAvatar.enabled
 @State private var revision=0
 var body:some View {
  Section(L10n.text("Avatares 3D")){
   Toggle(L10n.text("Activar avatares"),isOn:$enabled).onChange(of:enabled){_,value in
    LocalAvatar.enabled=value
    config.objectWillChange.send()
   }
   picker("Añadir modelo 3D (.glb)","glb")
   picker("Añadir datos Mii (.dat)","dat")
   picker("Añadir personaje Mii (.ffsd)","ffsd")
   Text("Mii es una marca de Nintendo. WirePulse no está afiliado a Nintendo.").font(.caption)
   Text(L10n.text("Elige DAT y FFSD para usar tu Mii de cuerpo completo, o selecciona un GLB. Los archivos son locales.")).font(.caption).foregroundStyle(.secondary)
  }.id(revision)
 }
 private func picker(_ title:String,_ ext:String)->some View {
  HStack{
   Button(L10n.text(title)){
    let panel=NSOpenPanel()
    panel.allowedContentTypes=[UTType(filenameExtension:ext) ?? .data]
    guard panel.runModal() == .OK,let url=panel.url else{return}
    if ext=="ffsd" && (try? LocalAvatar.validate(LocalAvatar.source("dat"),"dat")) == nil || ext=="ffsd" && !LocalAvatar.selected("dat"){
     let notice=NSAlert();notice.messageText="Faltan los datos Mii"
     notice.informativeText="Primero importa FFLResHigh.dat. WirePulse no distribuye estos datos. Debes obtenerlos por tu cuenta en Internet de una fuente autorizada. Mii es una marca de Nintendo. WirePulse no está afiliado a Nintendo."
     notice.runModal();return
    }
    do{try LocalAvatar.select(url,ext);revision+=1;config.objectWillChange.send()}
    catch{let alert=NSAlert();alert.messageText=L10n.text("Datos de avatar no válidos");alert.runModal()}
   }
   let status=LocalAvatar.status(ext)
   Button(L10n.text("Deseleccionar")){
    LocalAvatar.clear(ext);revision+=1;config.objectWillChange.send()
   }.disabled(status == nil)
   if let status{Text(L10n.text(status)).font(.caption).foregroundStyle(.secondary)}
  }
 }
}
