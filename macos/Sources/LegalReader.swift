import AppKit
import SwiftUI

@MainActor
enum LegalReader {
    private static weak var current: NSWindow?
    static func show(_ root: URL) {
        if let current { current.makeKeyAndOrderFront(nil); return }
        let window = NSWindow(contentViewController: NSHostingController(rootView: DocumentBrowser(root: root)))
        window.title = L10n.text("Privacidad y licencias")
        window.setContentSize(NSSize(width: 880, height: 600))
        window.center()
        window.isReleasedWhenClosed = false
        current = window
        window.makeKeyAndOrderFront(nil)
    }
}

private struct LegalDocument: Decodable, Identifiable, Sendable {
    let es, en, language, body: String
    var id: String { en }
    var title: String { L10n.language == "es" ? es : en }
}

private struct DocumentBrowser: View {
    let root: URL
    @State private var documents: [LegalDocument] = []
    @State private var selection: String?
    @State private var query = ""
    @State private var failed = false
    private var filtered: [LegalDocument] {
        documents.filter { query.isEmpty || $0.title.localizedCaseInsensitiveContains(query) }
    }
    var body: some View {
        NavigationSplitView {
            List(filtered, selection: $selection) { item in
                Text(verbatim: item.title).tag(item.id)
            }
            .searchable(text: $query, prompt: Text(L10n.text("Buscar documento")))
            .onChange(of: query) { _,_ in selection = filtered.first?.id }
            .safeAreaInset(edge: .bottom) {
                Button(L10n.text("Abrir archivos originales")) { NSWorkspace.shared.open(root) }.padding()
            }
        } detail: {
            if let item = filtered.first(where: { $0.id == selection }) {
                ScrollView {
                    VStack(alignment: .leading, spacing: 16) {
                        Text(verbatim: item.title).font(.title.bold())
                        Text(verbatim: item.body).lineSpacing(4).textSelection(.enabled)
                    }.frame(maxWidth: .infinity, alignment: .leading).padding(24)
                }.id(item.id)
            } else if failed { Text(L10n.text("No se pudo leer la documentación.")) }
        }
        .frame(minWidth: 620, minHeight: 420)
        .task {
            let url = root.appendingPathComponent("reader.json")
            do {
                let pages = try await Task.detached {
                    try JSONDecoder().decode([LegalDocument].self, from: Data(contentsOf: url))
                }.value
                documents = pages.filter { $0.language.isEmpty || $0.language == L10n.language }
                selection = documents.first?.id
            } catch { failed = true }
        }
    }
}

struct LiveSessionLog: View {
    @State private var expanded = false
    @State private var log = ""
    @Environment(\.accessibilityReduceMotion) private var reduceMotion

    var body: some View {
        DisclosureGroup(isExpanded: $expanded) {
            ScrollViewReader { reader in
                ScrollView {
                    Text(verbatim: log).font(.system(.caption, design: .monospaced))
                        .textSelection(.enabled).frame(maxWidth: .infinity, alignment: .leading)
                    Color.clear.frame(height: 1).id("tail")
                }.frame(height: 210).onChange(of: log) { _,_ in reader.scrollTo("tail") }
            }
        } label: {
            Button {
                withAnimation(reduceMotion ? nil : .default) { expanded.toggle() }
            } label: {
                Text(L10n.text("Registro en directo")).frame(maxWidth: .infinity, alignment: .leading).contentShape(Rectangle())
            }.buttonStyle(.plain)
        }.task(id: expanded) {
            guard expanded else { return }
            let url = RecoverySession.log
            while !Task.isCancelled {
                let value = await Task.detached(priority: .utility) { () -> String in
                    guard let handle = try? FileHandle(forReadingFrom: url) else { return "" }
                    defer { try? handle.close() }
                    do {
                        let end = try handle.seekToEnd()
                        try handle.seek(toOffset: end > 16384 ? end - 16384 : 0)
                        let data = try handle.read(upToCount: 16384) ?? Data()
                        let text = String(decoding: data, as: UTF8.self)
                        return end > 16384 ? String(text.drop(while: { $0 != "\n" }).dropFirst()) : text
                    } catch { return "" }
                }.value
                guard !Task.isCancelled else { return }
                log = value.isEmpty ? L10n.text("Esperando registros…") : value
                try? await Task.sleep(nanoseconds: 2_000_000_000)
            }
        }
    }
}
