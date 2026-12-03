import AppKit
import ImageIO

final class ScreenshotItem: Identifiable, Equatable {
    let id = UUID()
    var url: URL
    var isClip: Bool
    var date: Date
    let addedAt = Date()
    var pixelSize: CGSize
    var thumb: NSImage?

    init(url: URL, isClip: Bool, date: Date, pixelSize: CGSize, thumb: NSImage?) {
        self.url = url; self.isClip = isClip; self.date = date; self.pixelSize = pixelSize; self.thumb = thumb
    }

    var fileName: String { url.lastPathComponent }
    static func == (a: ScreenshotItem, b: ScreenshotItem) -> Bool { a.id == b.id }
}

/// Ordered list of screenshots on the line (index 0 = newest). Main thread only.
final class ScreenshotStore: ObservableObject {
    @Published private(set) var items: [ScreenshotItem] = []
    private let settings: AppSettings
    private var pending = Set<String>()

    var onAdded: ((ScreenshotItem, Bool) -> Void)?   // (item, animate)
    var onRemoved: ((ScreenshotItem) -> Void)?

    init(settings: AppSettings) { self.settings = settings }

    private func find(_ url: URL) -> ScreenshotItem? {
        items.first { $0.url.standardizedFileURL.path == url.standardizedFileURL.path }
    }

    func add(_ url: URL, isClip: Bool, animate: Bool = true) {
        let key = url.standardizedFileURL.path
        guard find(url) == nil, !pending.contains(key) else { return }
        pending.insert(key)
        DispatchQueue.global(qos: .userInitiated).async {
            let (thumb, size) = ImageLoader.thumbnail(url)
            let date = (try? url.resourceValues(forKeys: [.contentModificationDateKey]).contentModificationDate) ?? Date()
            DispatchQueue.main.async {
                defer { self.pending.remove(key) }
                guard self.find(url) == nil, FileManager.default.fileExists(atPath: url.path) else { return }

                // A clipboard capture and a saved file with the same pixel size within 8 s are one shot.
                if let twin = self.items.first(where: { $0.isClip != isClip && size.width > 0 &&
                    $0.pixelSize == size && Date().timeIntervalSince($0.addedAt) < 8 }) {
                    if twin.isClip && !isClip {
                        try? FileManager.default.removeItem(at: twin.url)
                        twin.url = url
                        twin.isClip = false
                        self.objectWillChange.send()
                    } else if isClip {
                        try? FileManager.default.removeItem(at: url)
                    }
                    return
                }

                let item = ScreenshotItem(url: url, isClip: isClip, date: date, pixelSize: size, thumb: thumb)
                self.items.insert(item, at: 0)
                self.onAdded?(item, animate)
                self.trim()
            }
        }
    }

    func remove(_ item: ScreenshotItem) {
        guard let i = items.firstIndex(of: item) else { return }
        items.remove(at: i)
        onRemoved?(item)
    }

    func removeMissing() {
        for it in items where !FileManager.default.fileExists(atPath: it.url.path) { remove(it) }
    }

    func trim() {
        while items.count > settings.data.maxItems {
            let last = items.removeLast()
            onRemoved?(last)
        }
    }

    func loadInitial(_ files: [URL]) {
        DispatchQueue.global(qos: .utility).async {
            let sorted = files
                .compactMap { url -> (URL, Date)? in
                    guard let d = try? url.resourceValues(forKeys: [.contentModificationDateKey]).contentModificationDate else { return nil }
                    return (url, d)
                }
                .sorted { $0.1 > $1.1 }
                .prefix(self.settings.data.maxItems)
                .reversed()
            DispatchQueue.main.async {
                for (url, _) in sorted { self.add(url, isClip: ScreenshotStore.isClip(url), animate: false) }
            }
        }
    }

    static func isClip(_ url: URL) -> Bool { url.path.hasPrefix(AppPaths.clips.path) }
}

enum ImageLoader {
    /// Small thumbnail + original pixel size via ImageIO (handles PNG, JPEG, HEIC ...).
    static func thumbnail(_ url: URL, maxPixel: Int = 360) -> (NSImage?, CGSize) {
        guard let src = CGImageSourceCreateWithURL(url as CFURL, nil) else { return (nil, .zero) }
        var size = CGSize.zero
        if let props = CGImageSourceCopyPropertiesAtIndex(src, 0, nil) as? [CFString: Any],
           let w = props[kCGImagePropertyPixelWidth] as? Int, let h = props[kCGImagePropertyPixelHeight] as? Int {
            size = CGSize(width: w, height: h)
        }
        let opts: [CFString: Any] = [
            kCGImageSourceCreateThumbnailFromImageAlways: true,
            kCGImageSourceCreateThumbnailWithTransform: true,
            kCGImageSourceThumbnailMaxPixelSize: maxPixel
        ]
        guard let cg = CGImageSourceCreateThumbnailAtIndex(src, 0, opts as CFDictionary) else { return (nil, size) }
        return (NSImage(cgImage: cg, size: NSSize(width: cg.width, height: cg.height)), size)
    }
}
