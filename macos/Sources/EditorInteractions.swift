import AppKit
import SwiftUI

/// The viewport changes only the presentation. Scene geometry remains in canvas points.
final class EditorViewport: NSView {
    let document = NSView()
    private var zoom: CGFloat = 1

    override init(frame: NSRect) {
        super.init(frame: frame)
        wantsLayer = true
        layer?.masksToBounds = true
        autoresizesSubviews = false
        document.frame = CGRect(origin: .zero, size: frame.size)
        addSubview(document)
    }

    required init?(coder: NSCoder) { fatalError() }

    override func setFrameSize(_ newSize: NSSize) {
        super.setFrameSize(newSize)
        guard newSize.width > 0, newSize.height > 0 else { return }
        document.setFrameSize(newSize)
        updateBounds(origin: bounds.origin)
    }

    private func updateBounds(origin: CGPoint) {
        let extent = CGSize(width: frame.width / zoom, height: frame.height / zoom)
        func limit(_ value: CGFloat, _ document: CGFloat, _ visible: CGFloat) -> CGFloat {
            let remainder = document - visible
            return remainder < 0 ? remainder / 2 : min(remainder, max(0, value))
        }
        let next = CGRect(x: limit(origin.x, document.frame.width, extent.width),
                          y: limit(origin.y, document.frame.height, extent.height),
                          width: extent.width, height: extent.height)
        CATransaction.begin()
        CATransaction.setDisableActions(true)
        bounds = next
        CATransaction.commit()
    }

    func magnify(by factor: CGFloat, at windowPoint: CGPoint? = nil) {
        guard factor.isFinite && factor > 0 else { return }
        let anchor = windowPoint.map { convert($0, from: nil) } ?? CGPoint(x: bounds.midX, y: bounds.midY)
        let previous = zoom
        zoom = min(4, max(0.5, zoom * factor))
        let ratio = previous / zoom
        updateBounds(origin: CGPoint(x: anchor.x - (anchor.x - bounds.minX) * ratio,
                                    y: anchor.y - (anchor.y - bounds.minY) * ratio))
    }

    override func magnify(with event: NSEvent) {
        guard event.magnification != 0, !event.phase.contains(.cancelled) else { return }
        magnify(by: 1 + event.magnification, at: event.locationInWindow)
    }

    override func scrollWheel(with event: NSEvent) { scroll(with: event) }

    func resetZoom() {
        zoom = 1
        updateBounds(origin: .zero)
    }

    func scroll(with event: NSEvent) {
        guard zoom > 1 else { return }
        let scale: CGFloat = event.hasPreciseScrollingDeltas ? 1 : 16
        var dx = event.scrollingDeltaX
        var dy = event.scrollingDeltaY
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
