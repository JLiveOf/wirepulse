import AppKit
import Combine
import SwiftUI

/// The viewport changes only the presentation. Scene geometry remains in canvas points.
final class EditorViewport: NSView {
    let document = NSView()
    private var zoom: CGFloat = 1
    private var transition: CADisplayLink?
    private var transitionTick: ((CFTimeInterval) -> Void)?
    private var transitioningOut = false
    private var pendingOrigin: CGPoint?
    private static let motionKey = "WirePulse.viewport"
    var viewportChanged: (() -> Void)?
    weak var input: EditorCanvasView?
    var documentPointsPerViewPoint: CGFloat {1 / zoom}
    func layoutEditorInput() {
        input?.updateViewport(desktop:document.frame.size,visible:bounds)
    }

    override init(frame: NSRect) {
        super.init(frame: frame)
        wantsLayer = true
        layer?.masksToBounds = true
        autoresizesSubviews = false
        document.frame = CGRect(origin: .zero, size: frame.size)
        addSubview(document)
        updateBounds(origin: .zero)
    }

    required init?(coder: NSCoder) { fatalError() }

    override func hitTest(_ point: NSPoint) -> NSView? {
        let local=convert(point,from:superview)
        if bounds.contains(local), !document.frame.contains(local), let input, !input.isHidden {
            return input
        }
        return super.hitTest(point)
    }

    override func setFrameSize(_ newSize: NSSize) {
        super.setFrameSize(newSize)
        guard newSize.width > 0, newSize.height > 0 else { return }
        document.setFrameSize(newSize)
        updateBounds(origin: bounds.origin)
    }

    // AppKit measures the vertical gutter from the bottom edge.
    private static let initialZoom: CGFloat = 0.68
    private func transitionOrigin(at scale: CGFloat, reserveInspector: Bool) -> CGPoint {
        CGPoint(x: frame.width * (1 - 1 / scale) * (reserveInspector ? 0.20 : 0.50),
                y: frame.height * (1 - 1 / scale) * 0.693)
    }

    var animatedDesktop: CGRect? {
        guard let point = pendingOrigin else { return nil }
        return CGRect(x:-point.x*zoom, y:-point.y*zoom, width:frame.width*zoom, height:frame.height*zoom)
    }

    private func updateBounds(origin: CGPoint) {
        let extent = CGSize(width: frame.width / zoom, height: frame.height / zoom)
        func limit(_ value: CGFloat, _ document: CGFloat, _ visible: CGFloat) -> CGFloat {
            let remainder = document - visible
            return min(max(0,remainder),max(min(0,remainder),value))
        }
        let next = CGRect(x: limit(origin.x, document.frame.width, extent.width),
                          y: limit(origin.y, document.frame.height, extent.height),
                          width: extent.width, height: extent.height)
        CATransaction.begin()
        CATransaction.setDisableActions(true)
        bounds = next
        // The overlay already covers the full travel during a transition.
        if transition == nil { layoutEditorInput() }
        CATransaction.commit()
        viewportChanged?()
    }

    private var showControls: (() -> Void)?
    func enterEditor(reserveInspector: Bool = true, controls: (() -> Void)? = nil) {
        guard !transitioningOut else { return }
        animate(to: Self.initialZoom, reserveInspector: reserveInspector)
        if transition == nil { controls?() } else { showControls = controls }
    }

    func returnToDesktop(completion: (() -> Void)? = nil) {
        transitioningOut = true
        input?.isHidden = true
        animate(to:1,completion:completion)
    }

    private func animate(to target: CGFloat, reserveInspector: Bool = false, completion: (() -> Void)? = nil) {
        stopTransition()
        guard window != nil, !NSWorkspace.shared.accessibilityDisplayShouldReduceMotion,
              abs(zoom-target)>0.0001 else {
            zoom=target
            updateBounds(origin:transitionOrigin(at: target, reserveInspector: reserveInspector))
            completion?()
            return
        }
        // Keep the backing store stable instead of allocating a larger Retina
        // canvas on every tick. The viewport clips the unused margins.
        if let input, !input.isHidden {
            let end = CGRect(origin: transitionOrigin(at: target, reserveInspector: reserveInspector),
                             size: CGSize(width: frame.width/target, height: frame.height/target))
            input.updateViewport(desktop: document.frame.size, visible: bounds.union(end))
        }
        // Animate a live layer tree. AppKit only needs the final coordinate
        // change, so video, Metal and SwiftUI do not relayout at each scale.
        let camera = document.layer
        var start: CFTimeInterval?
        let fromZoom=zoom
        let fromOrigin=bounds.origin
        transitionTick = { [weak self] timestamp in
            guard let self else { return }
            // Start the full duration on the first display callback, after initial layout.
            let origin = start ?? timestamp
            if start == nil, let camera {
                let anchor = CGPoint(x: camera.position.x, y: camera.position.y)
                let end = self.transitionOrigin(at: target, reserveInspector: reserveInspector)
                let motion = CAKeyframeAnimation(keyPath: "transform")
                motion.values = (0...60).map { step -> NSValue in
                    let t = CGFloat(step)/60
                    let e = t*t*(3-2*t)
                    let ratio = 1 + (target/fromZoom-1)*e
                    let x = fromOrigin.x + (end.x-fromOrigin.x)*e
                    let y = fromOrigin.y + (end.y-fromOrigin.y)*e
                    var m = CATransform3DMakeScale(ratio, ratio, 1)
                    m.m41 = fromOrigin.x + (anchor.x-x)*ratio - anchor.x
                    m.m42 = fromOrigin.y + (anchor.y-y)*ratio - anchor.y
                    return NSValue(caTransform3D: m)
                }
                motion.duration = 0.28
                motion.beginTime = camera.convertTime(origin, from:nil)
                motion.fillMode = .both
                motion.isRemovedOnCompletion = false
                if let link = self.transition { motion.preferredFrameRateRange = link.preferredFrameRateRange }
                camera.add(motion, forKey:Self.motionKey)
            }
            start = origin
            let progress=min(1,max(0,(timestamp-origin)/0.28))
            let eased=CGFloat(progress*progress*(3-2*progress))
            self.zoom=fromZoom+(target-fromZoom)*eased
            let destination=self.transitionOrigin(at: target, reserveInspector: reserveInspector)
            let point = CGPoint(x:fromOrigin.x*(1-eased)+destination.x*eased,
                                y:fromOrigin.y*(1-eased)+destination.y*eased)
            if camera != nil {
                self.pendingOrigin = point
                self.viewportChanged?()
            } else {
                self.updateBounds(origin:point)
            }
            if progress>=1 {
                self.stopTransition()
                completion?()
            }
        }
        let link = displayLink(target: self, selector: #selector(advanceTransition(_:)))
        if let hz = window?.screen?.maximumFramesPerSecond, hz > 0 {
            let rate = Float(hz)
            link.preferredFrameRateRange = CAFrameRateRange(minimum: min(60, rate), maximum: rate, preferred: rate)
        }
        transition = link
        link.add(to: .main, forMode: .common)
    }

    @objc private func advanceTransition(_ link: CADisplayLink) {
        transitionTick?(link.targetTimestamp)
    }

    override func viewDidMoveToWindow() {
        super.viewDidMoveToWindow()
        if window == nil { stopTransition() }
    }

    private func stopTransition() {
        let wasAnimating = transition != nil
        transition?.invalidate()
        transition = nil
        transitionTick = nil
        if let point = pendingOrigin {
            pendingOrigin = nil
            CATransaction.begin()
            CATransaction.setDisableActions(true)
            document.layer?.removeAnimation(forKey: Self.motionKey)
            updateBounds(origin: point)
            CATransaction.commit()
        } else if wasAnimating, window != nil, !transitioningOut { layoutEditorInput() }
        let reveal = showControls
        showControls = nil
        if !transitioningOut, window != nil { reveal?() }
    }

    func magnify(by factor: CGFloat, at windowPoint: CGPoint? = nil) {
        guard !transitioningOut, factor.isFinite && factor > 0 else { return }
        stopTransition()
        let anchor = windowPoint.map { convert($0, from: nil) } ?? CGPoint(x: bounds.midX, y: bounds.midY)
        guard anchor.x.isFinite,anchor.y.isFinite else{return}
        let previous = zoom
        zoom = min(4, max(0.5, zoom * factor))
        let ratio = previous / zoom
        updateBounds(origin: CGPoint(x: anchor.x - (anchor.x - bounds.minX) * ratio,
                                    y: anchor.y - (anchor.y - bounds.minY) * ratio))
    }

    override func magnify(with event: NSEvent) {
        if let input {input.magnify(with:event);return}
        guard event.magnification != 0, !event.phase.contains(.cancelled) else { return }
        magnify(by: 1 + event.magnification, at: event.locationInWindow)
    }

    override func scrollWheel(with event: NSEvent) {
        if let input {input.scrollWheel(with:event)} else {scroll(with:event)}
    }

    func resetZoom() {
        guard !transitioningOut else{return}
        stopTransition()
        zoom = 1
        updateBounds(origin: .zero)
    }

    func pan(byWindowDelta delta: CGVector) {
        guard !transitioningOut, zoom != 1, delta.dx.isFinite, delta.dy.isFinite else { return }
        stopTransition()
        updateBounds(origin: CGPoint(x: bounds.minX - delta.dx / zoom,
                                     y: bounds.minY - delta.dy / zoom))
    }

    func scroll(with event: NSEvent) {
        guard !transitioningOut else{return}
        if event.modifierFlags.contains(.control) {
            guard event.momentumPhase.isEmpty, event.scrollingDeltaY != 0 else { return }
            let scale: CGFloat = event.hasPreciseScrollingDeltas ? 0.012 : 0.12
            magnify(by: exp(event.scrollingDeltaY * scale), at: event.locationInWindow)
            return
        }
        guard zoom != 1 else { return }
        stopTransition()
        let scale: CGFloat = event.hasPreciseScrollingDeltas ? 1 : 16
        var dx = event.scrollingDeltaX
        var dy = event.scrollingDeltaY
        guard dx.isFinite,dy.isFinite else{return}
        if !event.hasPreciseScrollingDeltas && dx == 0 && event.modifierFlags.contains(.shift) {
            dx = dy
            dy = 0
        }
        // AppKit deltas already incorporate the user's scrolling direction and momentum.
        updateBounds(origin: CGPoint(x: bounds.minX - dx * scale / zoom,
                                     y: bounds.minY + dy * scale / zoom))
    }
}

struct EditorHaptics {
    enum Target: Equatable {
        case horizontal(Double), vertical(Double), value(Double)
    }

    private var previous: [Target] = []
    private var feedbackTime: TimeInterval = -.infinity

    mutating func track(_ targets: [Target], pattern: NSHapticFeedbackManager.FeedbackPattern = .alignment) {
        defer { previous = targets }
        guard targets.contains(where: { !previous.contains($0) }) else { return }
        let now = ProcessInfo.processInfo.systemUptime
        guard now - feedbackTime >= 0.075 else { return }
        feedbackTime = now
        NSHapticFeedbackManager.defaultPerformer.perform(pattern, performanceTime: .now)
    }

    mutating func clear() { previous.removeAll(keepingCapacity: true) }
}

/// Keep SwiftUI's native slider and add feedback only during an interactive drag.
struct HapticSlider: View {
    private let value: Binding<Double>
    private let range: ClosedRange<Double>
    private let step: Double?
    private let onEditingChanged: (Bool) -> Void
    @State private var editing = false
    @State private var feedback = EditorHaptics()

    init(value: Binding<Double>, in range: ClosedRange<Double>, step: Double? = nil,
         onEditingChanged: @escaping (Bool) -> Void = { _ in }) {
        self.value = value
        self.range = range
        self.step = step
        self.onEditingChanged = onEditingChanged
    }

    private var detents: [Double] {
        let middle = (range.lowerBound + range.upperBound) / 2
        let midpoint = step.map { range.lowerBound + ((middle - range.lowerBound) / $0).rounded() * $0 } ?? middle
        return [range.lowerBound, range.lowerBound < 0 && range.upperBound > 0 ? 0 : midpoint, range.upperBound]
    }

    private var trackedValue: Binding<Double> {
        Binding(get: { value.wrappedValue }, set: { next in
            let previous = value.wrappedValue
            value.wrappedValue = next
            guard editing, previous != next else { return }
            let tolerance = (range.upperBound - range.lowerBound) * 0.002
            let reached = detents.filter { target in
                abs(next - target) <= tolerance ||
                (previous < target && target < next) || (next < target && target < previous)
            }
            feedback.track(reached.map(EditorHaptics.Target.value), pattern: .levelChange)
        })
    }

    private func editingChanged(_ active: Bool) {
        editing = active
        feedback.clear()
        onEditingChanged(active)
    }

    var body: some View {
        if let step {
            Slider(value: trackedValue, in: range, step: step, onEditingChanged: editingChanged)
        } else {
            Slider(value: trackedValue, in: range, onEditingChanged: editingChanged)
        }
    }
}

/// A repeating triangular mesh behind the editor preview, driven only by time.
final class EditorMeshView: NSView {
    private let mesh = CAShapeLayer()
    private let surface = CALayer()
    private let driftLayer = CALayer()
    private let columns = CAReplicatorLayer()
    private let rows = CAReplicatorLayer()
    private let label = CATextLayer()
    private let repeatPitch: CGFloat = 352
    private var meshSize: CGSize = .zero
    private var edges: [CAGradientLayer] = []
    private let pitch: CGFloat = 44

    override init(frame: NSRect) {
        super.init(frame: frame)
        autoresizingMask = [.width,.height]
        wantsLayer = true
        layer?.backgroundColor = NSColor(calibratedRed:0.035,green:0.05,blue:0.08,alpha:1).cgColor
        layer?.masksToBounds = true
        layer?.addSublayer(surface)
        surface.addSublayer(driftLayer)
        driftLayer.addSublayer(mesh)
        driftLayer.addSublayer(rows)
        rows.addSublayer(columns)
        columns.addSublayer(label)
        label.string = "EDITOR MODE"
        label.font = NSFont.monospacedSystemFont(ofSize:16, weight:.regular)
        label.fontSize = 16
        label.bounds = CGRect(x:0,y:0,width:140,height:22)
        label.position = CGPoint(x:-3*repeatPitch,y:-3*repeatPitch)
        label.foregroundColor = NSColor(calibratedRed:0.56,green:0.67,blue:0.76,alpha:0.39).cgColor
        label.setAffineTransform(CGAffineTransform(rotationAngle:.pi/4))
        columns.instanceTransform = CATransform3DMakeTranslation(repeatPitch,0,0)
        rows.instanceTransform = CATransform3DMakeTranslation(repeatPitch/2,repeatPitch,0)
        for _ in 0..<4 {
            let shade=CAGradientLayer()
            shade.colors=[NSColor.black.cgColor,NSColor.black.withAlphaComponent(0).cgColor]
            shade.isHidden=true
            layer?.addSublayer(shade)
            edges.append(shade)
        }
        mesh.fillColor = nil
        mesh.strokeColor = NSColor(calibratedRed:0.16,green:0.29,blue:0.43,alpha:1).cgColor
        mesh.lineWidth = 0.85
    }
    required init?(coder: NSCoder) { fatalError() }
    override func hitTest(_ point: NSPoint) -> NSView? { nil }

    func fade(around rect: CGRect, enabled: Bool) {
        if !enabled && edges.allSatisfy({ $0.isHidden }) { return }
        let band: CGFloat = 36
        let layout: [(CGRect, CGPoint, CGPoint)] = [
            (CGRect(x:rect.minX-band,y:rect.minY-band,width:band,height:rect.height+2*band),CGPoint(x:1,y:0.5),CGPoint(x:0,y:0.5)),
            (CGRect(x:rect.maxX,y:rect.minY-band,width:band,height:rect.height+2*band),CGPoint(x:0,y:0.5),CGPoint(x:1,y:0.5)),
            (CGRect(x:rect.minX,y:rect.minY-band,width:rect.width,height:band),CGPoint(x:0.5,y:1),CGPoint(x:0.5,y:0)),
            (CGRect(x:rect.minX,y:rect.maxY,width:rect.width,height:band),CGPoint(x:0.5,y:0),CGPoint(x:0.5,y:1))
        ]
        CATransaction.begin()
        CATransaction.setDisableActions(true)
        for (shade, geometry) in zip(edges, layout) {
            shade.isHidden = !enabled
            shade.frame = geometry.0
            shade.startPoint = geometry.1
            shade.endPoint = geometry.2
        }
        CATransaction.commit()
    }

    func bind(to viewport: EditorViewport, draft: Configuration) -> AnyCancellable {
        func usesMesh(_ scene: SceneDocument?) -> Bool {
            scene?.items.contains {
                $0.isBackground && $0.visible && $0.opacity > 0 && $0.backgroundMode == "mesh"
            } ?? false
        }
        viewport.viewportChanged = { [weak self,weak viewport,weak draft] in
            guard let self,let viewport,let draft else{return}
            let area = viewport.animatedDesktop.map { self.convert($0, from:viewport.superview) }
                ?? self.convert(viewport.document.bounds,from:viewport.document)
            self.pose(area:area)
            self.fade(around:area,enabled:usesMesh(draft.scene))
        }
        viewport.viewportChanged?()
        return draft.$scene.map(usesMesh).removeDuplicates().dropFirst().sink { [weak viewport] _ in
            DispatchQueue.main.async{[weak viewport] in viewport?.viewportChanged?()}
        }
    }
    private func pose(area: CGRect) {
        guard bounds.width > 0 else { return }
        let scale = area.width / bounds.width
        guard scale.isFinite, scale > 0 else { return }
        let period = 2 * repeatPitch * scale
        CATransaction.begin()
        CATransaction.setDisableActions(true)
        surface.position = CGPoint(x:area.minX.truncatingRemainder(dividingBy:period),
                                   y:area.minY.truncatingRemainder(dividingBy:period))
        surface.setAffineTransform(CGAffineTransform(scaleX:scale,y:scale))
        CATransaction.commit()
    }

    override func layout() {
        super.layout()
        if meshSize != bounds.size {
            meshSize = bounds.size
            label.contentsScale = window?.backingScaleFactor ?? NSScreen.main?.backingScaleFactor ?? 1
            let margin = 3 * repeatPitch
            let width = bounds.width * 2 + margin, height = bounds.height * 2 + margin
            let path = CGMutablePath()
            for y in stride(from:-margin,through:height,by:pitch) {
                path.move(to:CGPoint(x:-margin,y:y));path.addLine(to:CGPoint(x:width,y:y))
            }
            for x in stride(from:-margin,through:width,by:pitch) {
                path.move(to:CGPoint(x:x,y:-margin));path.addLine(to:CGPoint(x:x,y:height))
            }
            let diagonal = width + height + 2 * margin
            for y in stride(from:-margin-diagonal,through:height,by:pitch) {
                path.move(to:CGPoint(x:-margin,y:y))
                path.addLine(to:CGPoint(x:width,y:y+width+margin))
            }
            mesh.path = path
            rows.instanceCount = Int(ceil((height+margin)/repeatPitch))+1
            columns.instanceCount = Int(ceil((width+margin)/repeatPitch))+rows.instanceCount
        }
        if NSWorkspace.shared.accessibilityDisplayShouldReduceMotion {
            driftLayer.removeAnimation(forKey:"drift")
        } else if driftLayer.animation(forKey:"drift") == nil {
            let drift = CABasicAnimation(keyPath:"position")
            drift.fromValue = CGPoint.zero
            drift.toValue = CGPoint(x:2*repeatPitch,y:-2*repeatPitch)
            drift.duration = Double(8*repeatPitch/pitch)
            drift.timingFunction = CAMediaTimingFunction(name:.linear)
            drift.repeatCount = .infinity
            driftLayer.add(drift,forKey:"drift")
        }
    }
}
