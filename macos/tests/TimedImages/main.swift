import AppKit

let path = CommandLine.arguments[1]
let first = TimedImageView()
first.load(path)
guard let original = first.image else { fatalError("Missing GIF") }
var samples = [Double]()
for _ in 0..<11 {
  autoreleasepool {
    let start = ProcessInfo.processInfo.systemUptime
    let copies = (0..<32).map { _ -> TimedImageView in
      let view = TimedImageView()
      view.load(path)
      precondition(view.image === original)
      return view
    }
    samples.append((ProcessInfo.processInfo.systemUptime - start) * 1000)
    withExtendedLifetime(copies) {}
  }
}
let other = TimedImageView()
other.load(path)
other.suspend(false)
let deadline = Date().addingTimeInterval(1)
while other.image === original && Date() < deadline {
  RunLoop.main.run(until: Date().addingTimeInterval(0.005))
}
other.suspend(true)
precondition(other.image != nil && other.image !== original && first.image === original)
let paused = other.image
first.load("")
RunLoop.main.run(until: Date().addingTimeInterval(0.1))
precondition(other.image === paused && first.image == nil)
print("PASS independent GIF playback, median ms per 32 copies", samples.sorted()[5])
