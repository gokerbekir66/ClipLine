import Foundation

/// Watches the macOS screenshot location (`defaults read com.apple.screencapture location`,
/// default ~/Desktop), optionally the Desktop and a custom folder, with DispatchSource vnode events.
final class ScreenshotWatcher {
    static let imageExts: Set<String> = ["png", "jpg", "jpeg", "heic", "heif", "tiff", "tif", "gif", "bmp", "webp"]
    static let shotPrefixes = ["screenshot", "screen shot", "schermafbeelding", "bildschirmfoto",
                               "ekran görüntüsü", "ekran resmi", "capture", "cleanshot"]

    private struct Watch {
        let url: URL
        let source: DispatchSourceFileSystemObject
        var known: Set<String>
    }

    private var watches: [Watch] = []
    private let queue = DispatchQueue(label: "clipline.watcher")
    private let onCreated: (URL) -> Void
    private let onDeleted: () -> Void

    init(onCreated: @escaping (URL) -> Void, onDeleted: @escaping () -> Void) {
        self.onCreated = onCreated
        self.onDeleted = onDeleted
    }

    static func isImage(_ url: URL) -> Bool { imageExts.contains(url.pathExtension.lowercased()) }

    static var desktop: URL { FileManager.default.homeDirectoryForCurrentUser.appendingPathComponent("Desktop") }

    /// `defaults read com.apple.screencapture location`, falls back to ~/Desktop.
    static var screencaptureLocation: URL {
        let p = Process()
        p.executableURL = URL(fileURLWithPath: "/usr/bin/defaults")
        p.arguments = ["read", "com.apple.screencapture", "location"]
        let pipe = Pipe()
        p.standardOutput = pipe
        p.standardError = Pipe()
        do {
            try p.run()
            p.waitUntilExit()
            let out = String(data: pipe.fileHandleForReading.readDataToEndOfFile(), encoding: .utf8)?
                .trimmingCharacters(in: .whitespacesAndNewlines) ?? ""
            if p.terminationStatus == 0, !out.isEmpty {
                let path = (out as NSString).expandingTildeInPath
                var isDir: ObjCBool = false
                if FileManager.default.fileExists(atPath: path, isDirectory: &isDir), isDir.boolValue {
                    return URL(fileURLWithPath: path, isDirectory: true)
                }
            }
        } catch {}
        return desktop
    }

    static func activeFolders(_ s: SettingsData) -> [URL] {
        var list = [screencaptureLocation]
        if s.watchDesktop { list.append(desktop) }
        if let c = s.customFolder { list.append(URL(fileURLWithPath: c, isDirectory: true)) }
        var seen = Set<String>()
        return list.filter { FileManager.default.fileExists(atPath: $0.path) && seen.insert($0.standardizedFileURL.path).inserted }
    }

    static func images(in dir: URL) -> [URL] {
        let items = (try? FileManager.default.contentsOfDirectory(at: dir, includingPropertiesForKeys: [.contentModificationDateKey],
                                                                  options: [.skipsHiddenFiles])) ?? []
        return items.filter(isImage)
    }

    /// Files to hang at start-up: screenshots in the capture location (+ desktop by name), clips, custom folder.
    static func initialFiles(_ s: SettingsData) -> [URL] {
        let loc = screencaptureLocation
        func looksLikeShot(_ u: URL) -> Bool {
            let n = u.lastPathComponent.lowercased()
            return shotPrefixes.contains { n.hasPrefix($0) }
        }
        var files = images(in: loc).filter { loc.path == desktop.path ? looksLikeShot($0) : true }
        files += images(in: AppPaths.clips)
        if let c = s.customFolder { files += images(in: URL(fileURLWithPath: c)) }
        if s.watchDesktop && loc.path != desktop.path { files += images(in: desktop).filter(looksLikeShot) }
        return files
    }

    func restart(_ s: SettingsData) {
        stop()
        for dir in ScreenshotWatcher.activeFolders(s) {
            let fd = open(dir.path, O_EVTONLY)
            guard fd >= 0 else { continue }
            let src = DispatchSource.makeFileSystemObjectSource(fileDescriptor: fd, eventMask: [.write, .rename, .delete], queue: queue)
            let known = Set(ScreenshotWatcher.images(in: dir).map { $0.lastPathComponent })
            let index = watches.count
            watches.append(Watch(url: dir, source: src, known: known))
            src.setEventHandler { [weak self] in self?.scan(index) }
            src.setCancelHandler { close(fd) }
            src.resume()
            NSLog("ClipLine: watching \(dir.path)")
        }
    }

    /// Directory changed: diff the listing. macOS writes ".Screenshot…" (hidden) first and renames it, so
    /// hidden files are skipped and the final name shows up as new.
    private func scan(_ i: Int) {
        guard i < watches.count else { return }
        let dir = watches[i].url
        let now = Set(ScreenshotWatcher.images(in: dir).map { $0.lastPathComponent })
        let added = now.subtracting(watches[i].known)
        let removed = !watches[i].known.subtracting(now).isEmpty
        watches[i].known = now
        for name in added {
            let url = dir.appendingPathComponent(name)
            waitUntilReady(url) { [weak self] ok in if ok { self?.onCreated(url) } }
        }
        if removed { onDeleted() }
    }

    private func waitUntilReady(_ url: URL, attempt: Int = 0, last: Int64 = -1, done: @escaping (Bool) -> Void) {
        let size = (try? FileManager.default.attributesOfItem(atPath: url.path)[.size] as? Int64) ?? -1
        if size > 0 && size == last { done(true); return }
        if attempt > 50 { done(false); return }
        queue.asyncAfter(deadline: .now() + 0.12) { [weak self] in
            self?.waitUntilReady(url, attempt: attempt + 1, last: size, done: done)
        }
    }

    func stop() {
        watches.forEach { $0.source.cancel() }
        watches.removeAll()
    }
}
