// Issue #64: why ImageIO on GitHub's Mac reads every picture about 0.29 (affLuma) from every other decoder. Decodes a
// picture through ImageIO in several ways, so each can be measured by StandIn:
//   thumb      as Trovolve's ImageIOPictureDecoder: a thumbnail at full size with the transform, drawn in sRGB, high quality
//   thumbnone  the same, drawn with no interpolation
//   thumbsw    the same, asking ImageIO not to use hardware (kCGImageSourceUseHardwareAcceleration false)
//   full       the image itself (CGImageSourceCreateImageAtIndex), drawn in sRGB, turned the right way up by Trovolve
//   fullsw     the same, asking ImageIO not to use hardware
// Usage: probe <mode> <picture> <out> [uti]   (out: width, height as little-endian int32, then RGB row by row)
//        probe info <picture>...               each picture's image and thumbnail: colour space, depth, layout
//        probe patches                         known greys and colours, encoded and decoded each way
import CoreGraphics
import Foundation
import ImageIO
import UniformTypeIdentifiers

func fail(_ message: String, _ code: Int32) -> Never {
    FileHandle.standardError.write((message + "\n").data(using: .utf8)!)
    exit(code)
}

let noHardware = "kCGImageSourceUseHardwareAcceleration" as CFString

func source(_ data: Data, _ uti: String?) -> CGImageSource {
    var hint: [CFString: Any] = [:]
    if let uti { hint[kCGImageSourceTypeIdentifierHint] = uti }
    guard let s = CGImageSourceCreateWithData(data as CFData, hint as CFDictionary), CGImageSourceGetCount(s) > 0
    else { fail("not a picture ImageIO reads", 3) }
    return s
}

func image(_ s: CGImageSource, _ mode: String) -> (CGImage, Int) {
    let properties = CGImageSourceCopyPropertiesAtIndex(s, 0, nil) as? [CFString: Any] ?? [:]
    let width = properties[kCGImagePropertyPixelWidth] as? Int ?? 0
    let height = properties[kCGImagePropertyPixelHeight] as? Int ?? 0
    let orientation = properties[kCGImagePropertyOrientation] as? Int ?? 1
    var options: [CFString: Any] = [:]
    if mode.hasSuffix("sw") { options[noHardware] = false }
    if mode.hasPrefix("thumb") {
        options[kCGImageSourceCreateThumbnailFromImageAlways] = true
        options[kCGImageSourceCreateThumbnailWithTransform] = true
        options[kCGImageSourceThumbnailMaxPixelSize] = max(width, height)
        guard let i = CGImageSourceCreateThumbnailAtIndex(s, 0, options as CFDictionary) else { fail("not decoded", 5) }
        return (i, 1)
    }
    guard let i = CGImageSourceCreateImageAtIndex(s, 0, options as CFDictionary) else { fail("not decoded", 5) }
    return (i, orientation)
}

func draw(_ i: CGImage, interpolate: Bool) -> [UInt8] {
    let (w, h) = (i.width, i.height)
    var rgbx = [UInt8](repeating: 0, count: w * h * 4)
    let drawn: Bool = rgbx.withUnsafeMutableBytes { buffer in
        guard let context = CGContext(data: buffer.baseAddress, width: w, height: h, bitsPerComponent: 8, bytesPerRow: w * 4,
                                      space: CGColorSpace(name: CGColorSpace.sRGB)!, bitmapInfo: CGImageAlphaInfo.noneSkipLast.rawValue)
        else { return false }
        context.interpolationQuality = interpolate ? .high : .none
        context.draw(i, in: CGRect(x: 0, y: 0, width: w, height: h))
        return true
    }
    if !drawn { fail("not drawn", 6) }
    var rgb = [UInt8](repeating: 0, count: w * h * 3)
    for p in 0..<(w * h) { rgb[p * 3] = rgbx[p * 4]; rgb[p * 3 + 1] = rgbx[p * 4 + 1]; rgb[p * 3 + 2] = rgbx[p * 4 + 2] }
    return rgb
}

// Turned the right way up, as EXIF numbers the orientations (as Trovolve's other decoders do it).
func rotate(_ rgb: [UInt8], _ w: Int, _ h: Int, _ o: Int) -> ([UInt8], Int, Int) {
    if o <= 1 || o > 8 { return (rgb, w, h) }
    let (across, down) = o >= 5 ? (h, w) : (w, h)
    var out = [UInt8](repeating: 0, count: rgb.count)
    for y in 0..<down {
        for x in 0..<across {
            let (sx, sy): (Int, Int)
            switch o {
            case 2: (sx, sy) = (w - 1 - x, y)
            case 3: (sx, sy) = (w - 1 - x, h - 1 - y)
            case 4: (sx, sy) = (x, h - 1 - y)
            case 5: (sx, sy) = (y, x)
            case 6: (sx, sy) = (y, h - 1 - x)
            case 7: (sx, sy) = (w - 1 - y, h - 1 - x)
            default: (sx, sy) = (w - 1 - y, x)
            }
            let from = (sy * w + sx) * 3, to = (y * across + x) * 3
            out[to] = rgb[from]; out[to + 1] = rgb[from + 1]; out[to + 2] = rgb[from + 2]
        }
    }
    return (out, across, down)
}

func describe(_ i: CGImage) -> String {
    "\(i.width)x\(i.height) \(i.colorSpace?.name.map { $0 as String } ?? "no name") bpc \(i.bitsPerComponent) bpp \(i.bitsPerPixel) " +
    "alpha \(i.alphaInfo.rawValue) info \(i.bitmapInfo.rawValue)"
}

func decodeBytes(_ data: Data, _ mode: String, _ uti: String?) -> ([UInt8], Int, Int) {
    let (i, orientation) = image(source(data, uti), mode)
    let rgb = draw(i, interpolate: !mode.hasSuffix("none"))
    return rotate(rgb, i.width, i.height, orientation)
}

// Known greys and colours: drawn in sRGB, encoded as JPEG (best quality) and PNG, and read back each way.
func patches() {
    let colours: [(String, [UInt8])] = [
        ("grey 16", [16, 16, 16]), ("grey 64", [64, 64, 64]), ("grey 128", [128, 128, 128]), ("grey 192", [192, 192, 192]), ("grey 240", [240, 240, 240]),
        ("red", [200, 40, 40]), ("green", [40, 180, 60]), ("blue", [40, 60, 200]), ("skin", [224, 172, 140]), ("sky", [120, 170, 230]),
    ]
    let side = 64, w = side * colours.count, h = side
    var rgbx = [UInt8](repeating: 255, count: w * h * 4)
    for y in 0..<h { for x in 0..<w { let c = colours[x / side].1; for k in 0..<3 { rgbx[(y * w + x) * 4 + k] = c[k] } } }
    let provider = CGDataProvider(data: Data(rgbx) as CFData)!
    for (label, space) in [("sRGB", CGColorSpace(name: CGColorSpace.sRGB)!), ("untagged", CGColorSpaceCreateDeviceRGB())] {
        let picture = CGImage(width: w, height: h, bitsPerComponent: 8, bitsPerPixel: 32, bytesPerRow: w * 4, space: space,
                              bitmapInfo: CGBitmapInfo(rawValue: CGImageAlphaInfo.noneSkipLast.rawValue), provider: provider,
                              decode: nil, shouldInterpolate: false, intent: .defaultIntent)!
        for (type, uti) in [("JPEG", UTType.jpeg.identifier), ("PNG", UTType.png.identifier), ("HEIC", UTType.heic.identifier)] {
            let data = NSMutableData()
            guard let d = CGImageDestinationCreateWithData(data, uti as CFString, 1, nil) else { print("\(label) \(type): cannot encode"); continue }
            var props: [CFString: Any] = [kCGImageDestinationLossyCompressionQuality: 1.0]
            if label == "untagged" { props[kCGImageDestinationOptimizeColorForSharing] = false }
            CGImageDestinationAddImage(d, picture, props as CFDictionary)
            guard CGImageDestinationFinalize(d) else { print("\(label) \(type): cannot encode"); continue }
            for mode in ["thumb", "thumbsw", "full", "fullsw"] {
                let (rgb, _, _) = decodeBytes(data as Data, mode, uti)
                let values = colours.indices.map { i -> String in
                    let p = ((side / 2) * w + i * side + side / 2) * 3
                    return "\(rgb[p]),\(rgb[p + 1]),\(rgb[p + 2])"
                }
                print("\(label) \(type) \(mode): " + zip(colours.map { $0.0 }, values).map { "\($0)=\($1)" }.joined(separator: " "))
            }
        }
    }
}

let args = CommandLine.arguments
switch args.count > 1 ? args[1] : "" {
case "patches": patches()
case "info":
    for path in args.dropFirst(2) {
        guard let data = FileManager.default.contents(atPath: path) else { continue }
        let s = source(data, nil)
        print("\((path as NSString).lastPathComponent): image \(describe(image(s, "full").0)); thumbnail \(describe(image(s, "thumb").0))")
    }
case let mode where ["thumb", "thumbnone", "thumbsw", "full", "fullsw"].contains(mode):
    guard let data = FileManager.default.contents(atPath: args[2]) else { fail("cannot read \(args[2])", 2) }
    let (rgb, w, h) = decodeBytes(data, mode, args.count > 4 ? args[4] : nil)
    var out = Data(capacity: 8 + rgb.count)
    withUnsafeBytes(of: Int32(w).littleEndian) { out.append(contentsOf: $0) }
    withUnsafeBytes(of: Int32(h).littleEndian) { out.append(contentsOf: $0) }
    out.append(contentsOf: rgb)
    do { try out.write(to: URL(fileURLWithPath: args[3])) } catch { fail("cannot write \(args[3]): \(error)", 7) }
default: fail("usage: probe thumb|thumbnone|thumbsw|full|fullsw <picture> <out> [uti] | info <picture>... | patches", 1)
}
