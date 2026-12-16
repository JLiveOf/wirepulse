import CoreGraphics
import Foundation
import ImageIO
import UniformTypeIdentifiers

let source = URL(fileURLWithPath: CommandLine.arguments[1])
let output = URL(fileURLWithPath: CommandLine.arguments[2], isDirectory: true)
let centers = CommandLine.arguments.dropFirst(3).compactMap(Double.init)
guard centers.count == 3,
      let input = CGImageSourceCreateWithURL(source as CFURL, nil),
      let background = CGImageSourceCreateImageAtIndex(input, 0, nil) else {
    fatalError("Expected a Finder background, an output directory, and the icon positions.")
}

for scale in 1...2 {
    guard let context = CGContext(
        data: nil, width: background.width * scale, height: background.height * scale,
        bitsPerComponent: 8, bytesPerRow: 0, space: CGColorSpace(name: CGColorSpace.sRGB)!,
        bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue
    ) else {
        fatalError("Could not create the Finder background canvas.")
    }

    context.scaleBy(x: CGFloat(scale), y: CGFloat(scale))
    context.draw(background, in: CGRect(x: 0, y: 0, width: background.width, height: background.height))

    // Finder draws dark filename labels over custom picture backgrounds.
    let labelY = CGFloat(background.height) - centers[2]
    for (center, width) in zip(centers.prefix(2), [128.0, 152.0]) {
        let frame = CGRect(x: center - width / 2, y: labelY - 18, width: width, height: 36)
        context.addPath(CGPath(roundedRect: frame, cornerWidth: 18, cornerHeight: 18, transform: nil))
        context.setFillColor(red: 0.86, green: 0.90, blue: 0.96, alpha: 0.94)
        context.setStrokeColor(gray: 1, alpha: 0.65)
        context.setLineWidth(1)
        context.drawPath(using: .fillStroke)
    }

    let filename = scale == 1 ? "FinderBackground.png" : "FinderBackground@2x.png"
    guard let picture = context.makeImage(),
          let destination = CGImageDestinationCreateWithURL(
            output.appendingPathComponent(filename) as CFURL, UTType.png.identifier as CFString, 1, nil
          ) else {
        fatalError("Could not create the Finder background file.")
    }
    CGImageDestinationAddImage(destination, picture, nil)
    guard CGImageDestinationFinalize(destination) else {
        fatalError("Could not save the Finder background.")
    }
}
