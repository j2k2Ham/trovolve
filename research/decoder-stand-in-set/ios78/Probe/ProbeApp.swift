// Issue #78: mac64/probe.swift's decoding run on a real iPhone. The stand-in set is copied into the app's Documents/set
// (devicectl device copy to); launched with modes as arguments (thumb, thumbsw, patches), it writes each picture as the
// probe does (width and height as little-endian int32, then RGB) to Documents/<mode>/<path in the set>.rgb, the time each
// took to Documents/<mode>/times.tsv, and Documents/<mode>/done when every picture is written.
import Foundation
import SwiftUI
import UIKit

// The probe prints its patches; in the app they are kept for patches.txt.
var printed: [String] = []
func print(_ line: String) { printed.append(line) }

@main
struct ProbeApp: App {
    @StateObject private var run = Run()
    var body: some Scene {
        WindowGroup { Text(run.status).font(.system(.body, design: .monospaced)).padding().onAppear { run.start() } }
    }
}

final class Run: ObservableObject, @unchecked Sendable {
    @Published var status = "Waiting for a launch with modes"

    func start() {
        let modes = Array(ProcessInfo.processInfo.arguments.dropFirst().filter { ["thumb", "thumbsw", "full", "fullsw", "patches"].contains($0) })
        if modes.isEmpty { return }
        UIApplication.shared.isIdleTimerDisabled = true
        DispatchQueue.global(qos: .userInitiated).async { self.work(modes) }
    }

    private func say(_ s: String) { DispatchQueue.main.async { self.status = s } }

    private func work(_ modes: [String]) {
        let fm = FileManager.default
        let docs = fm.urls(for: .documentDirectory, in: .userDomainMask)[0]
        let set = docs.appendingPathComponent("set")
        let pictures = (fm.enumerator(atPath: set.path)?.compactMap { $0 as? String } ?? [])
            .filter { ["heic", "jpg", "jpeg", "png"].contains(($0 as NSString).pathExtension.lowercased()) }
            .sorted()
        for mode in modes {
            let out = docs.appendingPathComponent(mode)
            try? fm.removeItem(at: out)
            try? fm.createDirectory(at: out, withIntermediateDirectories: true)
            if mode == "patches" {
                printed = []
                patches()
                try? printed.joined(separator: "\n").write(to: out.appendingPathComponent("patches.txt"), atomically: true, encoding: .utf8)
                try? Data().write(to: out.appendingPathComponent("done"))
                continue
            }
            var times = "file\tms\n"
            for (i, rel) in pictures.enumerated() {
                say("\(mode) \(i + 1) of \(pictures.count)\n\(rel)")
                autoreleasepool {
                    guard let data = fm.contents(atPath: set.appendingPathComponent(rel).path) else { times += "\(rel)\tunreadable\n"; return }
                    let ext = (rel as NSString).pathExtension.lowercased()
                    let uti = ext == "png" ? "public.png" : ext == "heic" ? "public.heic" : "public.jpeg"
                    let started = DispatchTime.now().uptimeNanoseconds
                    let (rgb, w, h) = decodeBytes(data, mode, uti)
                    let ms = (DispatchTime.now().uptimeNanoseconds - started) / 1_000_000
                    var bytes = Data(capacity: 8 + rgb.count)
                    withUnsafeBytes(of: Int32(w).littleEndian) { bytes.append(contentsOf: $0) }
                    withUnsafeBytes(of: Int32(h).littleEndian) { bytes.append(contentsOf: $0) }
                    bytes.append(contentsOf: rgb)
                    let file = out.appendingPathComponent(rel + ".rgb")
                    try? fm.createDirectory(at: file.deletingLastPathComponent(), withIntermediateDirectories: true)
                    try? bytes.write(to: file)
                    times += "\(rel)\t\(ms)\n"
                }
            }
            try? times.write(to: out.appendingPathComponent("times.tsv"), atomically: true, encoding: .utf8)
            try? Data().write(to: out.appendingPathComponent("done"))
        }
        say("Done: " + modes.joined(separator: ", "))
    }
}
