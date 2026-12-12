import AppKit
import SwiftUI

enum RecoveryChoice { case restart, safeMode, close }

enum RecoverySession {
 static let marker = FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask)[0]
  .appendingPathComponent("WirePulse/active-session.json")
 struct Record: Codable {
  let pid: Int32
  let version: String
  let started: Date
 }
 static func interrupted() -> Record? {
  guard let data = try? Data(contentsOf: marker),
        let record = try? JSONDecoder().decode(Record.self, from: data),
        NSRunningApplication(processIdentifier: record.pid)?.bundleIdentifier != Bundle.main.bundleIdentifier else { return nil }
  return record
 }
 static let log = marker.deletingLastPathComponent().appendingPathComponent("session.log")
 static let previousLog = marker.deletingLastPathComponent().appendingPathComponent("previous-session.log")
 private static var writer: FileHandle?
 static func append(_ message: String) {
  try? writer?.write(contentsOf:Data((message+"\n").utf8))
 }
 static func crashReport(for session:Record)->URL? {
  let directory=FileManager.default.homeDirectoryForCurrentUser.appendingPathComponent("Library/Logs/DiagnosticReports")
  let files=(try? FileManager.default.contentsOfDirectory(at:directory,includingPropertiesForKeys:[.contentModificationDateKey,.fileSizeKey])) ?? []
  return files.filter{$0.lastPathComponent.hasPrefix("WirePulse-") && $0.pathExtension=="ips"}.sorted{$0.lastPathComponent>$1.lastPathComponent}.first{file in
   guard let values=try? file.resourceValues(forKeys:[.contentModificationDateKey,.fileSizeKey]),
         let date=values.contentModificationDate,date>=session.started,(values.fileSize ?? 0)<16*1024*1024,
         let data=try? Data(contentsOf:file),let line=data.firstIndex(of:10),
         let report=try? JSONSerialization.jsonObject(with:Data(data[(line+1)...])) as? [String:Any] else{return false}
   return (report["pid"] as? Int32)==session.pid
  }
 }
 static func begin() {
  let record = Record(pid: ProcessInfo.processInfo.processIdentifier,
                      version: UpdateManager.buildVersion, started: Date())
  guard let data = try? JSONEncoder().encode(record) else { return }
  try? FileManager.default.createDirectory(at: marker.deletingLastPathComponent(), withIntermediateDirectories: true)
  try? data.write(to: marker, options: .atomic)
  if FileManager.default.fileExists(atPath:log.path){
   try? FileManager.default.removeItem(at:previousLog)
   try? FileManager.default.moveItem(at:log,to:previousLog)
  }
  if FileManager.default.createFile(atPath:log.path,contents:nil,attributes:[.posixPermissions:0o600]){
   writer=try? FileHandle(forWritingTo:log)
   append("[\(record.started.ISO8601Format())] WirePulse \(record.version) pid=\(record.pid)")
   if let writer {
    fflush(stdout);fflush(stderr)
    _=dup2(writer.fileDescriptor,STDOUT_FILENO)
    _=dup2(writer.fileDescriptor,STDERR_FILENO)
    _=setvbuf(stdout,nil,_IONBF,0)
    _=setvbuf(stderr,nil,_IONBF,0)
   }
  }
 }
 static func end() { try? FileManager.default.removeItem(at: marker) }
}

struct RecoveryView: View {
 let session: RecoverySession.Record
 let choose: (RecoveryChoice) -> Void
 @Environment(\.accessibilityReduceMotion) private var reduceMotion
 @State private var details = false
 private var systemLanguage: String { Locale.preferredLanguages.first ?? "und" }
 private var summary: String {
  """
  WirePulse \(session.version)
  macOS \(ProcessInfo.processInfo.operatingSystemVersionString)
  arm64 · Metal
  \(L10n.text("Idioma de WirePulse")): \(L10n.language)
  \(L10n.text("Idioma del sistema")): \(systemLanguage)
  """
 }
 var body: some View {
  VStack(alignment: .leading, spacing: 16) {
   HStack(spacing: 16) {
    Text("😟").font(.system(size: 48)).accessibilityHidden(true)
    VStack(alignment: .leading, spacing: 5) {
     Text(L10n.text("WirePulse se ha cerrado inesperadamente")).font(.title2.bold())
     Text(L10n.text("Puedes reiniciar WirePulse o abrir solo los ajustes en modo seguro."))
      .foregroundStyle(.secondary)
    }
   }
   Text(summary).font(.callout).textSelection(.enabled)
    .frame(maxWidth: .infinity, alignment: .leading)
   Button {
    withAnimation(reduceMotion ? nil : .easeInOut(duration:0.18)) { details.toggle() }
   } label: {
    Label(L10n.text("Detalles técnicos"), systemImage: details ? "chevron.down" : "chevron.right")
     .frame(maxWidth: .infinity, alignment: .leading).contentShape(Rectangle())
   }.buttonStyle(.plain)
   VStack {
    VStack(alignment: .leading, spacing: 6) {
     Text(L10n.text("La sesión anterior no registró un cierre normal."))
     Text(L10n.text("Inicio de la sesión anterior") + " · " + session.started.formatted())
     if FileManager.default.fileExists(atPath:RecoverySession.log.path) {
      Button(L10n.language=="es" ? "Abrir registro completo de la sesión" : "Open full session log"){
       NSWorkspace.shared.open(RecoverySession.log)
      }
     }
     if let crash=RecoverySession.crashReport(for:session) {
      Button(L10n.language=="es" ? "Abrir informe de fallo de macOS" : "Open macOS crash report"){
       NSWorkspace.shared.open(crash)
      }
     }
     Button(L10n.text("Copiar detalles técnicos")) {
      let clipboard=NSPasteboard.general
      clipboard.clearContents()
      clipboard.setString(summary + "\n" + session.started.formatted(),forType:.string)
     }
    }.font(.callout).foregroundStyle(.secondary).textSelection(.enabled)
   }.frame(maxWidth: .infinity, alignment: .leading).opacity(details ? 1 : 0).accessibilityHidden(!details).allowsHitTesting(details)
   Text(L10n.text("El informe se abre como borrador. Puedes revisarlo antes de enviarlo."))
    .font(.callout).foregroundStyle(.secondary)
   Button(action: report) {
    if let url = Bundle.main.url(forResource: "support-github", withExtension: "png"),
       let icon = NSImage(contentsOf: url) {
     HStack {
      Image(nsImage: icon).resizable().frame(width: 16, height: 16)
      Text(L10n.text("Reportar un error en GitHub"))
     }
    } else {
     Text(L10n.text("Reportar un error en GitHub"))
    }
   }
   HStack {
    Button(L10n.text("Cerrar")) { choose(.close) }.keyboardShortcut(.cancelAction)
    Spacer()
    Button(L10n.text("Modo seguro")) { choose(.safeMode) }
    Button(L10n.text("Reiniciar WirePulse")) { choose(.restart) }.keyboardShortcut(.defaultAction)
   }
  }.padding(24).frame(width: 570)
 }
 private func report() {
  guard var link = URLComponents(string: "https://github.com/JLiveOf/wirepulse/issues/new") else { return }
  let body = "## " + L10n.text("WirePulse se ha cerrado inesperadamente") + "\n\n" + summary
  link.queryItems = [URLQueryItem(name: "body", value: body)]
  if let url = link.url { NSWorkspace.shared.open(url) }
 }
}
