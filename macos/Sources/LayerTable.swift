import SwiftUI
import UniformTypeIdentifiers

/// A fixed-height SwiftUI list. The inspector does not have to measure an
/// AppKit table while Sidecar is delivering a magnification or rotation.
struct LayerTable: View {
    static var dragStatus = "idle"
    private static let layerType = UTType(exportedAs:"dev.wirepulse.layer")
    @ObservedObject var model: SceneEditorModel
    @State private var draggedID: String?
    @State private var targetID: String?

    var body: some View {
        ScrollView {
            LazyVStack(spacing:2) {
                ForEach(Array(model.document.items.filter { !$0.isBackground }.reversed())) { item in
                    HStack(spacing:7) {
                        if !item.isBackground {
                        Text("⠿")
                            .accessibilityLabel(L10n.text("Arrastra ⠿ para ordenar · arriba queda delante"))
                            .onDrag {
                                draggedID=item.id
                                Self.dragStatus="started"
                                let provider=NSItemProvider()
                                provider.registerDataRepresentation(forTypeIdentifier:Self.layerType.identifier,visibility:.ownProcess){complete in
                                    complete(Data(item.id.utf8),nil)
                                    return nil
                                }
                                return provider
                            }
                        }
                        Text(item.name).opacity(item.visible ? 1 : 0.55)
                            .lineLimit(1)
                            .frame(maxWidth:.infinity,alignment:.leading)
                        Button {
                            model.toggleVisibility(item.id)
                        } label: {
                            Image(systemName:item.visible ? "eye" : "eye.slash")
                                .frame(width:24)
                        }.buttonStyle(.borderless)
                            .help(item.visible ? "Ocultar y pausar" : "Mostrar y reanudar")
                            .accessibilityLabel((item.visible ? "Ocultar y pausar " : "Mostrar y reanudar ")+item.name)
                        Button {
                            model.selected=item.id
                            model.change{$0.locked.toggle()}
                        } label: {
                            Image(systemName:item.locked ? "lock.fill" : "lock.open")
                                .frame(width:24)
                        }.buttonStyle(.borderless)
                            .accessibilityLabel(L10n.text(item.locked ? "Desbloquear objeto" : "Bloquear objeto")+" "+item.name)
                    }
                    .padding(.horizontal,6)
                    .frame(height:34)
                    .contentShape(Rectangle())
                    .background(model.selected==item.id ? Color.accentColor.opacity(0.25) : .clear,
                                in:RoundedRectangle(cornerRadius:5))
                    .overlay(alignment:.top) {
                        if targetID==item.id { Rectangle().fill(Color.accentColor).frame(height:2) }
                    }
                    .onTapGesture { model.selected=item.id }
                    .onDrop(of:[Self.layerType],delegate:LayerDrop(id:item.id,table:self))
                }
            }
        }
        .frame(height:180)
    }

    private struct LayerDrop: DropDelegate {
        let id: String
        let table: LayerTable

        func dropEntered(info:DropInfo) {
            guard let source=table.draggedID,source != id else{return}
            table.targetID=id
            LayerTable.dragStatus="over-row"
        }

        func dropExited(info:DropInfo) {
            if table.targetID==id{table.targetID=nil}
        }

        func dropUpdated(info:DropInfo)->DropProposal? { DropProposal(operation:.move) }

        func performDrop(info:DropInfo)->Bool {
            defer {table.draggedID=nil;table.targetID=nil}
            guard let source=table.draggedID,source != id else{return false}
            table.model.reorder(source,id,info.location.y<17)
            LayerTable.dragStatus="dropped"
            return true
        }
    }
}
