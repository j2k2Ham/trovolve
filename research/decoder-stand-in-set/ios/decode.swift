// Decodes one picture with ImageIO as Trovolve's ImageIOPictureDecoder does (Trovolve.Infrastructure/Imaging): turned
// the right way up, decoded whole, drawn in sRGB with high-quality interpolation. Built for the iPhone simulator, so
// that the simulator's ImageIO is measured; built for the Mac too, to show it gives what Trovolve's own decoder gives.
// Usage: decode <picture> <out> [uti]; <out> gets width and height as little-endian int32, then RGB row by row.
import CoreGraphics
import Foundation
import ImageIO

let args = CommandLine.arguments
func fail(_ message: String, _ code: Int32) -> Never {
    FileHandle.standardError.write((message + "\n").data(using: .utf8)!)
    exit(code)
}

guard let data = FileManager.default.contents(atPath: args[1]) else { fail("cannot read \(args[1])", 2) }
var hint: [CFString: Any] = [:]
if args.count > 3 { hint[kCGImageSourceTypeIdentifierHint] = args[3] }
guard let source = CGImageSourceCreateWithData(data as CFData, hint as CFDictionary), CGImageSourceGetCount(source) > 0
else { fail("not a picture ImageIO reads", 3) }
let properties = CGImageSourceCopyPropertiesAtIndex(source, 0, nil) as? [CFString: Any] ?? [:]
let width = properties[kCGImagePropertyPixelWidth] as? Int ?? 0
let height = properties[kCGImagePropertyPixelHeight] as? Int ?? 0
let orientation = properties[kCGImagePropertyOrientation] as? Int ?? 0
if width <= 0 || height <= 0 { fail("no size", 4) }
let (across, down) = orientation >= 5 ? (height, width) : (width, height)

let options: [CFString: Any] = [
    kCGImageSourceCreateThumbnailFromImageAlways: true,
    kCGImageSourceCreateThumbnailWithTransform: true,
    kCGImageSourceThumbnailMaxPixelSize: max(across, down),
]
guard let image = CGImageSourceCreateThumbnailAtIndex(source, 0, options as CFDictionary) else { fail("not decoded", 5) }

var rgbx = [UInt8](repeating: 0, count: across * down * 4)
let drawn: Bool = rgbx.withUnsafeMutableBytes { buffer in
    guard let context = CGContext(data: buffer.baseAddress, width: across, height: down, bitsPerComponent: 8, bytesPerRow: across * 4,
                                  space: CGColorSpace(name: CGColorSpace.sRGB)!, bitmapInfo: CGImageAlphaInfo.noneSkipLast.rawValue)
    else { return false }
    context.interpolationQuality = .high
    context.draw(image, in: CGRect(x: 0, y: 0, width: across, height: down))
    return true
}
if !drawn { fail("not drawn", 6) }

var out = Data(capacity: 8 + across * down * 3)
withUnsafeBytes(of: Int32(across).littleEndian) { out.append(contentsOf: $0) }
withUnsafeBytes(of: Int32(down).littleEndian) { out.append(contentsOf: $0) }
var rgb = [UInt8](repeating: 0, count: across * down * 3)
for i in 0..<(across * down) {
    rgb[i * 3] = rgbx[i * 4]; rgb[i * 3 + 1] = rgbx[i * 4 + 1]; rgb[i * 3 + 2] = rgbx[i * 4 + 2]
}
out.append(contentsOf: rgb)
do { try out.write(to: URL(fileURLWithPath: args[2])) } catch { fail("cannot write \(args[2]): \(error)", 7) }
