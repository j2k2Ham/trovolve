// Writes a JPEG of each picture through ImageIO, with the option iOS and macOS use to share a wide-colour picture
// (kCGImageDestinationOptimizeColorForSharing) or without it, and prints the name of the colour space it carries (issue #93).
// Built for the Mac (swiftc -O share.swift) or the iOS simulator (-target arm64-apple-ios27.3-simulator -sdk ...) and run
// there by `xcrun simctl spawn booted`.
//   share <out folder> share|plain <picture>...
import CoreGraphics
import Foundation
import ImageIO
import UniformTypeIdentifiers

let args = CommandLine.arguments
let outDir = URL(fileURLWithPath: args[1])
let sharing = args[2] == "share"
for path in args.dropFirst(3) {
    let source = CGImageSourceCreateWithURL(URL(fileURLWithPath: path) as CFURL, nil)!
    let out = outDir.appendingPathComponent(URL(fileURLWithPath: path).deletingPathExtension().lastPathComponent + ".jpg")
    let destination = CGImageDestinationCreateWithURL(out as CFURL, UTType.jpeg.identifier as CFString, 1, nil)!
    var options: [CFString: Any] = [kCGImageDestinationLossyCompressionQuality: 0.85]
    if sharing { options[kCGImageDestinationOptimizeColorForSharing] = true }
    // From the source, so the picture's details (capture time, orientation) go with it as a share sheet's copy keeps them.
    CGImageDestinationAddImageFromSource(destination, source, 0, options as CFDictionary)
    guard CGImageDestinationFinalize(destination) else { print("FAIL", path); continue }
    let back = CGImageSourceCreateImageAtIndex(CGImageSourceCreateWithURL(out as CFURL, nil)!, 0, nil)!
    print(out.lastPathComponent, back.colorSpace.flatMap { $0.name as String? } ?? "-", (back.colorSpace?.copyICCData() as Data?)?.count ?? 0)
}
