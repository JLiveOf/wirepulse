import AppKit
import Combine
import ScreenCaptureKit
import CoreVideo
import Metal
import SwiftUI
#if WIREPULSE_SYPHON
import Syphon
#endif

@MainActor
final class SyphonOutput: ObservableObject {
    static let shared = SyphonOutput()
    struct Display: Equatable, Identifiable {
        let id: String
        let title: String
        let window: CGWindowID
        let size: CGSize
    }

    nonisolated static var available: Bool {
        #if WIREPULSE_SYPHON
        true
        #else
        false
        #endif
    }

    @Published private(set) var enabled = false
    @Published private(set) var displays: [Display] = []
    @Published private(set) var status = ""
    @Published var display = "" { didSet { if display != oldValue { refresh() } } }
    @Published var height = 1080 { didSet { if height != oldValue { refresh() } } }
    @Published var fps = 60 { didSet { if fps != oldValue { refresh() } } }

    private(set) var activeWindow: CGWindowID?
    private var task: Task<Void, Never>?
    private var suspended = false
    #if WIREPULSE_SYPHON
    private var capture: SyphonCapture?
    #endif

    func setDisplays(_ value: [Display]) {
        guard displays != value else { return }
        displays = value
        if !value.contains(where: { $0.id == display }) {
            display = value.first?.id ?? ""
        } else { refresh() }
    }

    func setEnabled(_ value: Bool) {
        guard enabled != value else { return }
        enabled = value
        if enabled && !CGPreflightScreenCaptureAccess() {
            if !CGRequestScreenCaptureAccess() {
                fail("Permite la grabación de pantalla a WirePulse en Ajustes del Sistema y vuelve a activar la salida.")
                return
            }
        }
        refresh()
    }

    func setSuspended(_ value: Bool) {
        guard suspended != value else { return }
        suspended = value
        refresh()
    }

    private func fail(_ message: String) {
        enabled = false
        stop()
        status = message
        NSLog("WirePulse Syphon: %@", message)
    }

    private func stop() {
        task?.cancel()
        task = nil
        activeWindow = nil
        #if WIREPULSE_SYPHON
        capture?.stop()
        capture = nil
        #endif
    }

    private func refresh() {
        stop()
        status = ""
        guard enabled, !suspended, let source = displays.first(where: { $0.id == display }) else { return }
        #if WIREPULSE_SYPHON
        let h = height == 0 ? Int(source.size.height) : height
        let w = height == 0 ? Int(source.size.width) : Int((Double(h) * source.size.width / source.size.height).rounded())
        guard w > 0, h > 0, w <= 8192, h <= 4320 else {
            fail("Resolución de salida no válida.")
            return
        }
        let rate = fps
        task = Task { [weak self] in
            do {
                let content = try await SCShareableContent.excludingDesktopWindows(false, onScreenWindowsOnly: false)
                try Task.checkCancellation()
                guard let window = content.windows.first(where: {
                    $0.windowID == source.window && $0.owningApplication?.processID == ProcessInfo.processInfo.processIdentifier
                }) else {
                    NSLog("WirePulse Syphon: own windows visible to capture %d", content.windows.filter { $0.owningApplication?.processID == ProcessInfo.processInfo.processIdentifier }.count)
                    self?.fail("No se encontró la ventana del fondo de WirePulse.")
                    return
                }

                let session = try SyphonCapture(window: window, width: w, height: h, fps: rate) { [weak self] in
                    self?.fail("Se interrumpió la salida Syphon. Vuelve a activarla.")
                }
                try await session.start()
                if Task.isCancelled { session.stop(); return }
                self?.capture = session
                self?.activeWindow = source.window
                NSLog("WirePulse Syphon ready at %d x %d", w, h)
                self?.status = "WirePulse · \(w) × \(h) · \(rate) FPS"
            } catch {
                if !Task.isCancelled {
                    NSLog("Syphon output failed: %@", error.localizedDescription)
                    self?.fail("No se pudo iniciar la salida Syphon.")
                }
            }
        }
        #endif
    }
}

#if WIREPULSE_SYPHON
private final class SyphonCapture: NSObject, SCStreamOutput, SCStreamDelegate {
    private let server: SyphonMetalServer
    private let queue: MTLCommandQueue
    private let cache: CVMetalTextureCache
    private let delivery = DispatchQueue(label: "dev.wirepulse.syphon.frames")
    private let inFlight = DispatchSemaphore(value: 2)
    private let onFailure: @MainActor () -> Void
    private var stream: SCStream!
    private var closed = false

    init(window: SCWindow, width: Int, height: Int, fps: Int, onFailure: @escaping @MainActor () -> Void) throws {
        self.onFailure = onFailure
        var textureCache: CVMetalTextureCache?
        guard let device = MTLCreateSystemDefaultDevice(), let queue = device.makeCommandQueue(),
              CVMetalTextureCacheCreate(kCFAllocatorDefault, nil, device, nil, &textureCache) == kCVReturnSuccess,
              let textureCache,
              let server = SyphonMetalServer(name: "WirePulse", device: device, options: nil) as SyphonMetalServer?
        else { throw CocoaError(.featureUnsupported) }
        self.queue = queue
        self.cache = textureCache
        self.server = server
        super.init()
        let settings = SCStreamConfiguration()
        settings.width = width
        settings.height = height
        settings.minimumFrameInterval = CMTime(value: 1, timescale: CMTimeScale(fps))
        settings.queueDepth = 3
        settings.pixelFormat = kCVPixelFormatType_32BGRA
        settings.showsCursor = false
        settings.capturesAudio = false
        settings.ignoreShadowsSingleWindow = true
        stream = SCStream(filter: SCContentFilter(desktopIndependentWindow: window), configuration: settings, delegate: self)
        try stream.addStreamOutput(self, type: .screen, sampleHandlerQueue: delivery)
    }

    func start() async throws {
        do { try await stream.startCapture() }
        catch { stop(); throw error }
    }

    func stop() {
        let source = stream!
        delivery.sync { closed = true; server.stop() }
        try? source.removeStreamOutput(self, type: .screen)
        source.stopCapture { _ in }
    }

    func stream(_ stream: SCStream, didStopWithError error: Error) {
        delivery.async { [weak self] in
            guard let self, !self.closed else { return }
            NSLog("Syphon capture stopped: %@", error.localizedDescription)
            Task { @MainActor in self.onFailure() }
        }
    }

    func stream(_ stream: SCStream, didOutputSampleBuffer sample: CMSampleBuffer, of type: SCStreamOutputType) {
        guard type == .screen, !closed, server.hasClients, let image = sample.imageBuffer,
              inFlight.wait(timeout: .now()) == .success else { return }
        var pending: CVMetalTexture?
        let width = CVPixelBufferGetWidth(image), height = CVPixelBufferGetHeight(image)
        guard CVMetalTextureCacheCreateTextureFromImage(kCFAllocatorDefault, cache, image, nil,
                    .bgra8Unorm, width, height, 0, &pending) == kCVReturnSuccess,
              let pending, let texture = CVMetalTextureGetTexture(pending),
              let command = queue.makeCommandBuffer() else {
            inFlight.signal()
            return
        }
        server.publishFrameTexture(texture, on: command,
            imageRegion: CGRect(x: 0, y: 0, width: width, height: height), flipped: false)
        command.addCompletedHandler { [inFlight, pending, image] _ in
            withExtendedLifetime((pending, image)) { _ = inFlight.signal() }
        }
        command.commit()
    }
}
#endif

struct SyphonSettingsView: View {
    @ObservedObject var output = SyphonOutput.shared

    var body: some View {
        Section(L10n.text("Salida para OBS")) {
            Toggle(L10n.text("Activar salida para OBS"), isOn: Binding(
                get: { output.enabled }, set: { output.setEnabled($0) }))
            Picker(L10n.text("Monitor"), selection: $output.display) {
                ForEach(output.displays) { Text($0.title).tag($0.id) }
            }
            Picker(L10n.text("Resolución"), selection: $output.height) {
                Text(L10n.text("Original")).tag(0)
                Text("720p").tag(720)
                Text("1080p").tag(1080)
                Text("1440p").tag(1440)
                Text("4K").tag(2160)
            }
            Picker("FPS", selection: $output.fps) {
                Text("30 FPS").tag(30)
                Text("60 FPS").tag(60)
            }
            Text(L10n.text("En OBS añade una fuente Cliente Syphon y elige WirePulse."))
                .font(.caption).foregroundStyle(.secondary)
            if !output.status.isEmpty {
                Text(L10n.text(output.status)).font(.caption)
            }
        }
    }
}
