// Issue #67: test HEIC files for measuring how WIC upsamples chroma. Each 2 x 2 block of pixels has one random colour, so
// the stored chroma samples are known (libheif repeats them) and neighbouring samples are unrelated, which lets WIC's
// upsampling filter be fitted cleanly. Luma is kept mid-grey-ish so no colour clips. Written by ImageIO at 0.9 and 0.97
// quality: at best quality ImageIO keeps chroma whole (4:4:4), which shows nothing of upsampling.
// Usage: synth <out folder>
import CoreGraphics
import Foundation
import ImageIO
import UniformTypeIdentifiers

let folder = CommandLine.arguments[1]
var generator = SystemRandomNumberGenerator()
for quality in [0.9, 0.97] { for (name0, w, h) in [("blocks-512", 512, 512), ("blocks-1024x768", 1024, 768)] {
    let name = "\(name0)-q\(Int(quality * 100))"
    var rgbx = [UInt8](repeating: 255, count: w * h * 4)
    for by in stride(from: 0, to: h, by: 2) {
        for bx in stride(from: 0, to: w, by: 2) {
            let r = UInt8.random(in: 70...190, using: &generator), g = UInt8.random(in: 70...190, using: &generator), b = UInt8.random(in: 70...190, using: &generator)
            for y in by..<min(by + 2, h) { for x in bx..<min(bx + 2, w) { let i = (y * w + x) * 4; rgbx[i] = r; rgbx[i + 1] = g; rgbx[i + 2] = b } }
        }
    }
    let picture = CGImage(width: w, height: h, bitsPerComponent: 8, bitsPerPixel: 32, bytesPerRow: w * 4, space: CGColorSpace(name: CGColorSpace.sRGB)!,
                          bitmapInfo: CGBitmapInfo(rawValue: CGImageAlphaInfo.noneSkipLast.rawValue), provider: CGDataProvider(data: Data(rgbx) as CFData)!,
                          decode: nil, shouldInterpolate: false, intent: .defaultIntent)!
    let url = URL(fileURLWithPath: "\(folder)/\(name).heic")
    guard let d = CGImageDestinationCreateWithURL(url as CFURL, UTType.heic.identifier as CFString, 1, nil) else { fatalError("cannot write HEIC") }
    CGImageDestinationAddImage(d, picture, [kCGImageDestinationLossyCompressionQuality: quality] as CFDictionary)
    guard CGImageDestinationFinalize(d) else { fatalError("cannot finish \(name)") }
    print("\(name).heic")
} }
