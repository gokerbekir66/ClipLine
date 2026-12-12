import AppKit
import CryptoKit

/// Captures images copied to the pasteboard (⌘⌃⇧3 / ⌘⌃⇧4 "copy to clipboard" screenshots).
/// NSPasteboard has no change notification, so changeCount is polled.
final class ClipboardMonitor {
    static let selfType = NSPasteboard.PasteboardType("com.clipline.self")

    private let settings: AppSettings
    private let onCaptured: (URL) -> Void
    private var lastCount = NSPasteboard.general.changeCount
    private var lastHash: String?
    private var timer: Timer?

    init(settings: AppSettings, onCaptured: @escaping (URL) -> Void) {
        self.settings = settings
        self.onCaptured = onCaptured
        let t = Timer(timeInterval: 0.5, repeats: true) { [weak self] _ in self?.poll() }
        RunLoop.main.add(t, forMode: .common)
        timer = t
    }

    private func poll() {
        let pb = NSPasteboard.general
        guard pb.changeCount != lastCount else { return }
        lastCount = pb.changeCount
        guard settings.data.captureClipboard else { return }
        let types = pb.types ?? []
        if types.contains(ClipboardMonitor.selfType) || types.contains(.fileURL) { return }
        // Word, Excel, browsers … put a picture next to copied text: skip those unless asked for
        if !settings.data.captureTextCopies, types.contains(where: { [.string, .html, .rtf].contains($0) }) { return }

        var png: Data?
        if let d = pb.data(forType: .png) { png = d }
        else if let tiff = pb.data(forType: .tiff), let rep = NSBitmapImageRep(data: tiff) {
            png = rep.representation(using: .png, properties: [:])
        }
        guard let data = png, !data.isEmpty else { return }

        let hash = Insecure.SHA1.hash(data: data).map { String(format: "%02x", $0) }.joined()
        guard hash != lastHash else { return }
        lastHash = hash

        do {
            try FileManager.default.createDirectory(at: AppPaths.clips, withIntermediateDirectories: true)
            let f = DateFormatter()
            f.dateFormat = "yyyy-MM-dd HH.mm.ss.SSS"
            let url = AppPaths.clips.appendingPathComponent("Clip \(f.string(from: Date())).png")
            try data.write(to: url)
            cleanup()
            onCaptured(url)
        } catch { NSLog("ClipLine: clipboard save failed: \(error)") }
    }

    private func cleanup() {
        let files = ScreenshotWatcher.images(in: AppPaths.clips).sorted {
            let a = (try? $0.resourceValues(forKeys: [.contentModificationDateKey]).contentModificationDate) ?? .distantPast
            let b = (try? $1.resourceValues(forKeys: [.contentModificationDateKey]).contentModificationDate) ?? .distantPast
            return a > b
        }
        for f in files.dropFirst(150) { try? FileManager.default.removeItem(at: f) }
    }
}
