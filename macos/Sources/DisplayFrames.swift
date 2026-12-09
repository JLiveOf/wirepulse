import AppKit
import QuartzCore
import SwiftUI

/// Drives SwiftUI drawing on the display hosting the scene, including high refresh rate displays.
struct DisplayFrames<Content: View>: View {
  let active: Bool
  @ViewBuilder let content: (Double) -> Content
  @State private var timestamp = ProcessInfo.processInfo.systemUptime

  var body: some View {
    if active {
      content(timestamp).background {
        DisplayFrameSource { timestamp = $0 }.allowsHitTesting(false)
      }
    } else {
      content(ProcessInfo.processInfo.systemUptime)
    }
  }
}

private struct DisplayFrameSource: NSViewRepresentable {
  let frame: (Double) -> Void

  func makeNSView(context: Context) -> LinkView {
    let view = LinkView()
    view.frameCallback = frame
    return view
  }

  func updateNSView(_ view: LinkView, context: Context) {
    view.frameCallback = frame
  }

  static func dismantleNSView(_ view: LinkView, coordinator: ()) {
    view.stop()
  }

  final class LinkView: NSView {
    var frameCallback: ((Double) -> Void)?
    private var link: CADisplayLink?

    override func viewDidMoveToWindow() {
      super.viewDidMoveToWindow()
      stop()
      guard window != nil else { return }
      let link = displayLink(target:self,selector:#selector(tick(_:)))
      link.add(to:.main,forMode:.common)
      self.link = link
    }

    override func hitTest(_ point: NSPoint) -> NSView? { nil }

    func stop() {
      link?.invalidate()
      link = nil
    }

    @objc private func tick(_ link: CADisplayLink) {
      frameCallback?(link.targetTimestamp)
    }
  }
}
