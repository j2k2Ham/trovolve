// Issue #70: the colour space ImageIO gives each picture named on the command line, before Trovolve draws it in sRGB.
// Built for the Mac and for the iPhone simulator, as ios/decode.swift is. Prints one line a file:
// <file> | profile <ProfileName> | model <ColorModel> | image <CGImage colour space> | <its description>
import CoreGraphics
import Foundation
import ImageIO

for path in CommandLine.arguments.dropFirst() {
    guard let data = FileManager.default.contents(atPath: path),
          let source = CGImageSourceCreateWithData(data as CFData, nil), CGImageSourceGetCount(source) > 0
    else { print("\(path) | not read"); continue }
    let props = CGImageSourceCopyPropertiesAtIndex(source, 0, nil) as? [CFString: Any] ?? [:]
    let profile = props[kCGImagePropertyProfileName] as? String ?? "-"
    let model = props[kCGImagePropertyColorModel] as? String ?? "-"
    guard let image = CGImageSourceCreateImageAtIndex(source, 0, nil), let space = image.colorSpace
    else { print("\(path) | profile \(profile) | model \(model) | no image"); continue }
    let name = space.name as String? ?? "unnamed"
    let icc = space.copyICCData().map { "ICC \(CFDataGetLength($0)) bytes" } ?? "no ICC"
    let description = String(describing: space).replacingOccurrences(of: "\n", with: " ")
    print("\(path) | profile \(profile) | model \(model) | image \(name), \(icc), \(image.bitsPerComponent) bits | \(description)")
}
