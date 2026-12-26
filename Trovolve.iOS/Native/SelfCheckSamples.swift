// Makes what the self-check needs in a simulator's library beside the photos iphone.yml makes: a short video with a
// place and a camera in it, a photo dated on a camera's default day, two photos ten minutes apart, one with a place, and
// two of 48 megapixels, which an iPhone's main camera takes at most: they show what memory a scan needs.
// Run with `swift SelfCheckSamples.swift <folder>`; no part of the app.
import AVFoundation
import ImageIO

let folder = URL(fileURLWithPath: CommandLine.arguments[1])

/// A photo of one colour with a square in it, taken when and where said: a JPEG, or a HEIC when its name says so.
func photo(_ name: String, taken: String, shade: CGFloat, at place: (Double, Double)?, scale: CGFloat = 1) {
    let context = CGContext(data: nil, width: Int(640 * scale), height: Int(480 * scale), bitsPerComponent: 8, bytesPerRow: 0, space: CGColorSpace(name: CGColorSpace.sRGB)!, bitmapInfo: CGImageAlphaInfo.noneSkipLast.rawValue)!
    context.scaleBy(x: scale, y: scale)
    context.setFillColor(CGColor(red: shade, green: 0.5, blue: 1 - shade, alpha: 1))
    context.fill(CGRect(x: 0, y: 0, width: 640, height: 480))
    context.setFillColor(CGColor(red: 1, green: shade, blue: 0, alpha: 1))
    context.fill(CGRect(x: 600 * shade, y: 100, width: 150, height: 200))
    var details: [CFString: Any] = [
        kCGImagePropertyExifDictionary: [kCGImagePropertyExifDateTimeOriginal: taken, kCGImagePropertyExifDateTimeDigitized: taken],
        kCGImagePropertyTIFFDictionary: [kCGImagePropertyTIFFDateTime: taken, kCGImagePropertyTIFFMake: "Trovolve", kCGImagePropertyTIFFModel: "Self-check"],
    ]
    if let (latitude, longitude) = place {
        details[kCGImagePropertyGPSDictionary] = [
            kCGImagePropertyGPSLatitude: abs(latitude), kCGImagePropertyGPSLatitudeRef: latitude < 0 ? "S" : "N",
            kCGImagePropertyGPSLongitude: abs(longitude), kCGImagePropertyGPSLongitudeRef: longitude < 0 ? "W" : "E",
        ]
    }
    let file = CGImageDestinationCreateWithURL(folder.appendingPathComponent(name) as CFURL, (name.hasSuffix(".HEIC") ? "public.heic" : "public.jpeg") as CFString, 1, nil)!
    CGImageDestinationAddImage(file, context.makeImage()!, details as CFDictionary)
    guard CGImageDestinationFinalize(file) else { fatalError("\(name) could not be written") }
}

func words(_ identifier: AVMetadataIdentifier, _ value: String) -> AVMetadataItem {
    let item = AVMutableMetadataItem()
    item.identifier = identifier
    item.value = value as NSString
    return item
}

/// A second of video getting lighter.
func video(_ name: String) throws {
    let file = folder.appendingPathComponent(name)
    try? FileManager.default.removeItem(at: file)
    let writer = try AVAssetWriter(outputURL: file, fileType: .mov)
    writer.metadata = [words(.quickTimeMetadataLocationISO6709, "+46.0038-112.5348/"), words(.quickTimeMetadataMake, "Trovolve"), words(.quickTimeMetadataModel, "Self-check")]
    let input = AVAssetWriterInput(mediaType: .video, outputSettings: [AVVideoCodecKey: AVVideoCodecType.h264, AVVideoWidthKey: 640, AVVideoHeightKey: 480])
    let frames = AVAssetWriterInputPixelBufferAdaptor(assetWriterInput: input, sourcePixelBufferAttributes: [kCVPixelBufferPixelFormatTypeKey as String: kCVPixelFormatType_32ARGB])
    writer.add(input)
    guard writer.startWriting() else { fatalError("\(writer.error!)") }
    writer.startSession(atSourceTime: .zero)
    for i in 0..<30 {
        var made: CVPixelBuffer?
        CVPixelBufferCreate(nil, 640, 480, kCVPixelFormatType_32ARGB, nil, &made)
        let frame = made!
        CVPixelBufferLockBaseAddress(frame, [])
        memset(CVPixelBufferGetBaseAddress(frame)!, Int32(60 + i * 5), CVPixelBufferGetDataSize(frame))
        CVPixelBufferUnlockBaseAddress(frame, [])
        while !input.isReadyForMoreMediaData { usleep(1000) }
        frames.append(frame, withPresentationTime: CMTime(value: CMTimeValue(i), timescale: 30))
    }
    input.markAsFinished()
    let done = DispatchSemaphore(value: 0)
    writer.finishWriting { done.signal() }
    done.wait()
    guard writer.status == .completed else { fatalError("\(writer.error!)") }
}

photo("IMG_0101.JPG", taken: "2000:01:01 00:03:00", shade: 0.2, at: nil)
photo("IMG_0102.JPG", taken: "2026:05:02 10:00:00", shade: 0.5, at: (46.0038, -112.5348))
photo("IMG_0103.JPG", taken: "2026:05:02 10:10:00", shade: 0.8, at: nil)
try video("IMG_0104.MOV")
photo("IMG_0106.HEIC", taken: "2026:05:03 10:00:00", shade: 0.35, at: nil, scale: 12.6)
photo("IMG_0107.JPG", taken: "2026:05:04 10:00:00", shade: 0.65, at: nil, scale: 12.6)
