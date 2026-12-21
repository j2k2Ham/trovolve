// Decode each file through ImageIO and print its size, bit depth, colour space, the mean colour of the whole picture
// drawn at 64 x 64 in sRGB, and any gain map ImageIO finds. Run with: swift imageio.swift file.heic ...
import Foundation
import ImageIO
import CoreGraphics
for path in CommandLine.arguments.dropFirst() {
    let url = URL(fileURLWithPath: path)
    guard let src = CGImageSourceCreateWithURL(url as CFURL, nil) else { print("\(url.lastPathComponent): no source"); continue }
    let type = CGImageSourceGetType(src) as String? ?? "?"
    let props = CGImageSourceCopyPropertiesAtIndex(src, 0, nil) as? [String: Any] ?? [:]
    let w = props["PixelWidth"] ?? "?", h = props["PixelHeight"] ?? "?", o = props["Orientation"] ?? "-", d = props["Depth"] ?? "?", prof = props["ProfileName"] ?? "-"
    var line = "\(url.lastPathComponent): type=\(type) count=\(CGImageSourceGetCount(src)) props=\(w)x\(h) orient=\(o) depth=\(d) profile=\(prof)"
    let opts: [CFString: Any] = [kCGImageSourceShouldCacheImmediately: true]
    if let img = CGImageSourceCreateImageAtIndex(src, 0, opts as CFDictionary) {
        line += " | decoded \(img.width)x\(img.height) bpc=\(img.bitsPerComponent) cs=\(img.colorSpace?.name as String? ?? "nil")"
        // mean of a small centre patch, rendered to 8-bit sRGB
        let cw = 64, ch = 64
        if let ctx = CGContext(data: nil, width: cw, height: ch, bitsPerComponent: 8, bytesPerRow: cw * 4, space: CGColorSpace(name: CGColorSpace.sRGB)!, bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue) {
            ctx.interpolationQuality = .medium
            ctx.draw(img, in: CGRect(x: 0, y: 0, width: cw, height: ch))
            let p = ctx.data!.bindMemory(to: UInt8.self, capacity: cw * ch * 4)
            var s = [0.0, 0.0, 0.0]; var mx: UInt8 = 0
            for i in 0..<(cw * ch) { for c in 0..<3 { s[c] += Double(p[i * 4 + c]); mx = max(mx, p[i * 4 + c]) } }
            line += String(format: " meanRGB=%.0f,%.0f,%.0f max=%d", s[0] / Double(cw*ch), s[1] / Double(cw*ch), s[2] / Double(cw*ch), Int(mx))
        }
    } else { line += " | DECODE FAILED" }
    for t in [kCGImageAuxiliaryDataTypeISOGainMap, kCGImageAuxiliaryDataTypeHDRGainMap] {
        if let a = CGImageSourceCopyAuxiliaryDataInfoAtIndex(src, 0, t) as? [String: Any] {
            let desc = a[kCGImageAuxiliaryDataInfoDataDescription as String] as? [String: Any] ?? [:]
            line += " | aux \(t as String) \(desc["Width"] ?? "?")x\(desc["Height"] ?? "?")"
        }
    }
    print(line)
}
