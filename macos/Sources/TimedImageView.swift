import AppKit
import ImageIO

final class TimedImageView: NSImageView {
  private static let frames: NSCache<NSString, NSImage> = {
    let cache = NSCache<NSString, NSImage>()
    let memory = ProcessInfo.processInfo.physicalMemory
    let minimum: UInt64 = 25_165_824
    let maximum: UInt64 = 100_663_296
    let budget = Swift.max(minimum, memory / 48)
    cache.totalCostLimit = Int(Swift.min(maximum, budget))
    cache.countLimit = 512
    return cache
  }()
  private static func key(for url: URL) -> String? {
    let canonical = url.resolvingSymlinksInPath()
    guard let info = try? canonical.resourceValues(forKeys: [.contentModificationDateKey, .fileSizeKey, .fileResourceIdentifierKey]),
          let size = info.fileSize, let modified = info.contentModificationDate else { return nil }
    let identity = info.fileResourceIdentifier.map { String(describing: $0) } ?? ""
    return "\(canonical.absoluteString)|\(size)|\(modified.timeIntervalSinceReferenceDate)|\(identity)"
  }

  static func stillImage(_ url: URL) -> NSImage? {
    let key = key(for: url).map { ("\($0)|still") as NSString }
    if let key, let cached = frames.object(forKey: key) { return cached }
    guard let image = NSImage(contentsOf: url) else { return nil }
    let cost = image.representations.reduce(0.0) {
      $0 + 4 * Double($1.pixelsWide) * Double($1.pixelsHigh)
    }
    if let key, cost > 0, cost <= Double(frames.totalCostLimit) {
      frames.setObject(image, forKey: key, cost: Int(cost))
    }
    return image
  }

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
    resourceKey = Self.key(for: url)
    if let stillKey = resourceKey.map({ ("\($0)|still") as NSString }),
       let cached = Self.frames.object(forKey: stillKey) {
      image = cached
      return
    }
    guard let gif = CGImageSourceCreateWithURL(url as CFURL, nil),
          CGImageSourceGetType(gif) as String? == "com.compuserve.gif",
          CGImageSourceGetCount(gif) > 1 else {
      image = Self.stillImage(url)
      return
    }
    source = gif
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
