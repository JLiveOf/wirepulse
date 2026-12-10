import AppKit
import ImageIO

final class TimedImageView: NSImageView {
  private static let frames: NSCache<NSString, NSImage> = {
    let cache = NSCache<NSString, NSImage>()
    cache.totalCostLimit = 96 * 1024 * 1024
    cache.countLimit = 512
    return cache
  }()
  private var resourceKey: String?
  private var source: CGImageSource?
  private var frameEnds: [Double] = []
  private var timer: Timer?
  private var started = 0.0
  private var elapsed = 0.0
  private var frameIndex = -1
  private var paused = true

  func load(_ path: String) {
    timer?.invalidate()
    timer = nil
    source = nil
    resourceKey = nil
    frameEnds = []
    elapsed = 0
    frameIndex = -1
    image = nil
    guard !path.isEmpty else { return }
    let url = URL(fileURLWithPath: path)
    guard let gif = CGImageSourceCreateWithURL(url as CFURL, nil),
          CGImageSourceGetType(gif) as String? == "com.compuserve.gif",
          CGImageSourceGetCount(gif) > 1 else {
      image = NSImage(contentsOf: url)
      return
    }
    source = gif
    let canonical = url.resolvingSymlinksInPath()
    if let info = try? canonical.resourceValues(forKeys: [.contentModificationDateKey, .fileSizeKey]),
       let size = info.fileSize, let modified = info.contentModificationDate {
      resourceKey = "\(canonical.absoluteString)|\(size)|\(modified.timeIntervalSinceReferenceDate)"
    }
    var end = 0.0
    for index in 0..<CGImageSourceGetCount(gif) {
      let properties = CGImageSourceCopyPropertiesAtIndex(gif, index, nil) as? [String: Any]
      let delays = properties?[kCGImagePropertyGIFDictionary as String] as? [String: Any]
      let delay = delays?[kCGImagePropertyGIFUnclampedDelayTime as String] as? Double
        ?? delays?[kCGImagePropertyGIFDelayTime as String] as? Double ?? 0.1
      end += delay.isFinite && delay > 0 ? delay : 0.1
      frameEnds.append(end)
    }
    started = ProcessInfo.processInfo.systemUptime
    tick()
  }

  func suspend(_ value: Bool) {
    guard paused != value else { return }
    paused = value
    let now = ProcessInfo.processInfo.systemUptime
    if value {
      elapsed += now - started
      timer?.invalidate()
      timer = nil
    } else {
      started = now
      tick()
    }
  }

  private func tick() {
    guard let source, let duration = frameEnds.last else { return }
    let time = (elapsed + (paused ? 0 : ProcessInfo.processInfo.systemUptime - started))
      .truncatingRemainder(dividingBy: duration)
    let index = frameEnds.firstIndex { $0 > time } ?? 0
    if frameIndex != index {
      let key = resourceKey.map { "\($0)|\(index)" as NSString }
      if let key, let cached = Self.frames.object(forKey: key) {
        image = cached
        frameIndex = index
      } else if let frame = CGImageSourceCreateImageAtIndex(source, index, nil) {
        let decoded = NSImage(cgImage: frame, size: .zero)
        if let key {
          let (cost, overflow) = frame.bytesPerRow.multipliedReportingOverflow(by: frame.height)
          if !overflow, cost > 0, cost <= Self.frames.totalCostLimit {
            Self.frames.setObject(decoded, forKey: key, cost: cost)
          }
        }
        image = decoded
        frameIndex = index
      }
    }
    guard !paused else { return }
    let timer = Timer(timeInterval: max(0.001, frameEnds[index] - time), repeats: false) { [weak self] _ in
      self?.tick()
    }
    self.timer = timer
    RunLoop.main.add(timer, forMode: .common)
  }

  deinit { timer?.invalidate() }
}
