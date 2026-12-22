import AppKit
import SwiftUI

struct DesignShelf:View {
    struct Box:Codable {let id,kind:String; let x,y,w,h:Double; let visible:Bool}
    struct Revision:Codable,Identifiable {var id=UUID(),date=Date();let boxes:[Box]}
    struct Entry:Codable,Identifiable {var id=UUID();var name:String,current:Revision,history:[Revision]=[]}
    static let root=FileManager.default.urls(for:.applicationSupportDirectory,in:.userDomainMask)[0].appendingPathComponent("WirePulse/Designs")
    static func index(_ id:UUID)->URL {root.appendingPathComponent(id.uuidString+".json")}
    static func file(_ v:Revision)->URL {root.appendingPathComponent(v.id.uuidString+".wirepulse")}
    static func commit(_ e:Entry)throws {try JSONEncoder().encode(e).write(to:index(e.id),options:.atomic)}
    static let queue=DispatchQueue(label:"dev.wirepulse.designs",qos:.userInitiated)
    static func moved(_ a:Revision,_ b:Revision)->Bool {
        let left=a.boxes.sorted{$0.id<$1.id},right=b.boxes.sorted{$0.id<$1.id}
        return !left.elementsEqual(right){$0.id==$1.id && $0.x==$1.x && $0.y==$1.y}
    }
    static func replace(_ old:Entry,_ next:Revision,_ history:[Revision])throws {
        var entry=old;entry.current=next;entry.history=Array(history.prefix(5))
        try commit(entry)
        let keep=Set(([next]+entry.history).map{$0.id})
        for v in [old.current]+old.history where !keep.contains(v.id){try? FileManager.default.removeItem(at:file(v))}
    }
    static func record(_ config:Configuration,_ size:CGSize){
        guard let id=config.activeDesign else{return}
        let snapshot=config.preview()
        queue.async{
            do{
                guard FileManager.default.fileExists(atPath:index(id).path) else{return}
                let entry=try JSONDecoder().decode(Entry.self,from:Data(contentsOf:index(id)))
                try store(entry.name,snapshot,size,entry)
                DispatchQueue.main.async{NotificationCenter.default.post(name:.init("WirePulseShelfChanged"),object:nil)}
            }catch{DispatchQueue.main.async{let alert=NSAlert(error:error);alert.messageText="Escritorio guardado. TimePulse no pudo guardar esta versión.";alert.runModal()}}
        }
    }
    @discardableResult static func store(_ name:String,_ config:Configuration,_ size:CGSize,_ old:Entry?=nil)throws->UUID {
        let doc=config.scene ?? SceneDocument.migrate(config,size)
        let rev=Revision(boxes:doc.items.map{Box(id:$0.id,kind:$0.kind,x:$0.x,y:$0.y,w:$0.width,h:$0.height,visible:$0.visible)})
        try LayoutPackage.export(to:file(rev),config:config,size:size)
        do{
            if let old {
                let history=moved(old.current,rev) ? [old.current]+old.history : old.history
                try replace(old,rev,history)
                return old.id
            }
            let e=Entry(name:name,current:rev)
            try commit(e);return e.id
        }catch{try? FileManager.default.removeItem(at:file(rev));throw error}
    }
    static func copy(_ e:Entry)throws {
        var v=e.current;v.id=UUID();v.date=Date()
        try FileManager.default.copyItem(at:file(e.current),to:file(v))
        try commit(Entry(name:e.name+" · copia",current:v))
    }
    let config:Configuration
    @State private var entries=[Entry]()
    @State private var name=""
    @State private var message=""
    @State private var busy=false
    private var size:CGSize {NSScreen.screens.first(where:{config.storagePrefix=="display-"+displayKey($0)+"-"})?.frame.size ?? NSScreen.main?.frame.size ?? CGSize(width:1920,height:1080)}
    private var editing:Bool {NSApp.windows.contains{$0 is SceneEditorWindow && $0.isVisible}}
    func refresh(){
        do{
            try FileManager.default.createDirectory(at:Self.root,withIntermediateDirectories:true)
            let urls=try FileManager.default.contentsOfDirectory(at:Self.root,includingPropertiesForKeys:nil)
            entries=urls.filter{$0.pathExtension=="json"}.compactMap{url in
                guard let e=try? JSONDecoder().decode(Entry.self,from:Data(contentsOf:url)),url.lastPathComponent==Self.index(e.id).lastPathComponent else{message="No se pudo leer un diseño.";return nil}
                return e
            }.sorted{$0.current.date>$1.current.date}
        }catch{message=error.localizedDescription}
    }
    func ask(_ text:String,_ verb:String)->Bool {
        let alert=NSAlert();alert.messageText=text
        alert.addButton(withTitle:"Cancelar");alert.addButton(withTitle:verb)
        return alert.runModal() == .alertSecondButtonReturn
    }
    func perform(_ job:@escaping ()throws->Void){
        busy=true;message=""
        Self.queue.async{
            do{try job()}catch{DispatchQueue.main.async{message=error.localizedDescription}}
            DispatchQueue.main.async{busy=false;refresh()}
        }
    }
    func save(_ e:Entry?=nil){
        guard !editing else{message="Cierra el editor antes de guardar.";return}
        let label=e?.name ?? name.trimmingCharacters(in:.whitespacesAndNewlines)
        guard !label.isEmpty else{message="Escribe un nombre arriba.";return}
        let snapshot=config.preview(),viewport=size
        perform{let id=try Self.store(label,snapshot,viewport,e);DispatchQueue.main.async{config.activeDesign=id}}
    }
    func preview(_ v:Revision)->some View {
        Canvas{ctx,size in
            for b in v.boxes where b.visible && b.kind != "background" {
                let box=Path(CGRect(x:b.x*size.width,y:b.y*size.height,width:b.w*size.width,height:b.h*size.height))
                ctx.fill(box,with:.color(.cyan.opacity(0.16)))
                ctx.stroke(box,with:.color(.cyan),lineWidth:1)
            }
        }.frame(width:142,height:80).background(Color.black.opacity(0.65)).clipped()
    }
    func timeline(_ e:Entry)->some View {
        DisclosureGroup("TimePulse · "+String(e.history.count)+"/5"){
            Text("Solo se crea una versión al mover, añadir o quitar objetos.").foregroundStyle(.secondary)
            ForEach(e.history){v in
                HStack{
                    preview(v)
                    Text(v.date.formatted())
                    Button("Restaurar"){
                        guard ask("¿Restaurar «"+e.name+"» del "+v.date.formatted()+"? La versión actual pasará al historial. El escritorio no cambiará hasta cargar el diseño.","Restaurar") else{return}
                        perform{
                            let tmp=FileManager.default.temporaryDirectory.appendingPathComponent(UUID().uuidString)
                            defer{try? FileManager.default.removeItem(at:tmp)}
                            _=try LayoutPackage.load(Self.file(v),destination:tmp)
                            try Self.replace(e,v,[e.current]+e.history.filter{$0.id != v.id})
                            DispatchQueue.main.async{if config.activeDesign==e.id{config.activeDesign=nil}}
                        }
                    }
                }
            }
            if !e.history.isEmpty {
                Button("Borrar historial"){
                    if ask("¿Borrar el historial de «"+e.name+"»? Se conservará la versión actual.","Borrar historial"){
                        perform{try Self.replace(e,e.current,[])}
                    }
                }
            }
        }
    }
    func card(_ e:Entry)->some View {
        VStack(alignment:.leading,spacing:9){
            HStack{
                preview(e.current)
                VStack(alignment:.leading){
                    Text(e.name).font(.headline)
                    Text(e.current.date.formatted()+" · "+String(e.current.boxes.count)+" objetos")
                    Text(Set(e.current.boxes.map{$0.kind}).sorted().joined(separator:" · ")).foregroundStyle(.secondary)
                }
            }
            HStack{
                Button("Cargar"){
                    guard ask("¿Sustituir el escritorio activo por «"+e.name+"»?","Cargar") else{return}
                    perform{
                        let p=try LayoutPackage.load(Self.file(e.current))
                        DispatchQueue.main.async{if editing{message="Cierra el editor antes de cargar."}else{p.apply(config);config.activeDesign=e.id;message="Diseño cargado."}}
                    }
                }
                Button("Renombrar"){
                    let label=name.trimmingCharacters(in:.whitespacesAndNewlines)
                    guard !label.isEmpty else{message="Escribe un nombre arriba.";return}
                    guard ask("¿Cambiar «"+e.name+"» por «"+label+"»?","Renombrar") else{return}
                    perform{var copy=e;copy.name=label;try Self.commit(copy)}
                }
                Button("Duplicar"){perform{try Self.copy(e)}}
                Button("Exportar"){
                    let viewport=size
                    perform{
                        let folder=FileManager.default.temporaryDirectory.appendingPathComponent(UUID().uuidString)
                        let package=try LayoutPackage.load(Self.file(e.current),destination:folder)
                        DispatchQueue.main.async{
                            let snapshot=config.preview()
                            package.apply(snapshot)
                            ShareDesign.offer(snapshot,viewport,cleanup:folder)
                        }
                    }
                }
                Button("Eliminar"){
                    guard ask("¿Eliminar «"+e.name+"» y su historial? El escritorio activo se conservará.","Eliminar") else{return}
                    perform{
                        try FileManager.default.removeItem(at:Self.index(e.id))
                        DispatchQueue.main.async{if config.activeDesign==e.id{config.activeDesign=nil}}
                        for v in [e.current]+e.history{try? FileManager.default.removeItem(at:Self.file(v))}
                    }
                }
            }
            if config.activeDesign==e.id {Text("Vinculado · Guardar en el editor actualiza esta copia.")}
            timeline(e)
        }.padding().frame(maxWidth:.infinity,alignment:.leading).background(.quaternary,in:RoundedRectangle(cornerRadius:10))
    }
    var body:some View {
        VStack(alignment:.leading){
            Text("Biblioteca de diseños").font(.title2.bold())
            HStack{
                TextField("Nombre del diseño",text:$name)
                Button("Guardar y vincular"){save()}
                Button("Actualizar lista"){refresh()}
            }
            Text(message).foregroundStyle(.secondary)
            ScrollView{LazyVStack{if entries.isEmpty{Text("Guarda tu primer diseño para verlo aquí.")};ForEach(entries){e in card(e)}}}
        }.padding(20).frame(minWidth:660,minHeight:460).disabled(busy).onAppear{refresh()}.onReceive(NotificationCenter.default.publisher(for:.init("WirePulseShelfChanged"))){_ in refresh()}
    }
    static weak var current:Configuration?
    static var panel:NSWindow?
    static func open(_ source:Configuration){
        if let panel,panel.isVisible {if current === source{panel.makeKeyAndOrderFront(nil);return};panel.close()}
        current=source
        let window=NSWindow(contentViewController:NSHostingController(rootView:DesignShelf(config:source)))
        window.title="WirePulse · Biblioteca de diseños"
        window.isReleasedWhenClosed=false;window.setContentSize(NSSize(width:750,height:560))
        panel=window;window.center();window.makeKeyAndOrderFront(nil)
    }
}
