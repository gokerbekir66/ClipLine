import AppKit
import SwiftUI

/// Borderless, transparent, non-activating panel that can still take key events (Esc, scroll).
final class KeyPanel: NSPanel {
    override var canBecomeKey: Bool { true }
    override var canBecomeMain: Bool { false }
}

/// Owns the full-width clothesline panel, its physics engine and the input monitors.
final class ClotheslineController {
    let panel: KeyPanel
    let engine: LineEngine
    private let store: ScreenshotStore
    private let settings: AppSettings
    private let clipboard: ClipboardMonitor?
    private var monitors: [Any] = []
    private var closedAt = Date.distantPast

    var anchorY: () -> CGFloat = { EdgeTabPanel.primaryScreen.visibleFrame.midY }
    var onOpenChanged: ((Bool) -> Void)?
    var onSettings: (() -> Void)?
    var onFolder: (() -> Void)?

    init(store: ScreenshotStore, settings: AppSettings, clipboard: ClipboardMonitor?) {
        self.store = store
        self.settings = settings
        self.clipboard = clipboard
        engine = LineEngine(settings: settings, store: store)
        panel = KeyPanel(contentRect: NSRect(x: 0, y: 0, width: 800, height: kBandHeight),
                         styleMask: [.borderless, .nonactivatingPanel], backing: .buffered, defer: false)
        panel.isFloatingPanel = true
        panel.level = .floating
        panel.collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary, .ignoresCycle]
        panel.isOpaque = false
        panel.backgroundColor = .clear
        panel.hasShadow = false
        panel.hidesOnDeactivate = false

        let actions = LineActions(
            copy: { [weak self] in self?.copy($0) },
            open: { NSWorkspace.shared.open($0.url) },
            reveal: { NSWorkspace.shared.activateFileViewerSelecting([$0.url]) },
            remove: { [weak store] in store?.remove($0) },
            beginDrag: { [weak self] in self?.beginDrag() },
            close: { [weak self] in self?.retract() },
            settings: { [weak self] in self?.retract(); self?.onSettings?() },
            folder: { [weak self] in self?.retract(); self?.onFolder?() })

        let host = NSHostingView(rootView: ClotheslineView(engine: engine, store: store, settings: settings, actions: actions))
        host.wantsLayer = true
        host.layer?.backgroundColor = NSColor.clear.cgColor
        panel.contentView = host

        engine.onFinishedClosing = { [weak self] in self?.panel.orderOut(nil) }
        engine.onDragEnded = { [weak self] in
            guard let s = self else { return }
            s.panel.ignoresMouseEvents = false
            if !s.panel.frame.contains(NSEvent.mouseLocation) { s.retract() } // dropped somewhere else
        }

        // horizontal scrolling with the wheel / trackpad
        monitors.append(NSEvent.addLocalMonitorForEvents(matching: .scrollWheel) { [weak self] e in
            guard let s = self, e.window === s.panel else { return e }
            let k: Double = e.hasPreciseScrollingDeltas ? 1.0 : 12.0
            s.engine.scrollTarget -= (Double(e.scrollingDeltaY) + Double(e.scrollingDeltaX)) * k
            return nil
        } as Any)
        // Esc rolls the line up
        monitors.append(NSEvent.addLocalMonitorForEvents(matching: .keyDown) { [weak self] e in
            guard let s = self, e.window === s.panel, e.keyCode == 53 else { return e }
            s.retract()
            return nil
        } as Any)
        // a click in any other app rolls the line up
        monitors.append(NSEvent.addGlobalMonitorForEvents(matching: [.leftMouseDown, .rightMouseDown]) { [weak self] _ in
            guard let s = self, s.engine.isOpen, !s.engine.dragging else { return }
            s.retract()
        } as Any)
    }

    var isOpen: Bool { engine.isOpen }

    func toggle() {
        if engine.isOpen { retract() }
        else if Date().timeIntervalSince(closedAt) > 0.25 { open() }
    }

    func open() {
        guard !engine.isOpen else { return }
        let vf = EdgeTabPanel.primaryScreen.visibleFrame
        let top = min(vf.maxY, anchorY() + CGFloat(kRopeY0))
        panel.setFrame(NSRect(x: vf.minX, y: top - CGFloat(kBandHeight), width: vf.width, height: CGFloat(kBandHeight)), display: true)
        engine.width = Double(vf.width)
        panel.orderFrontRegardless()
        panel.makeKey()
        engine.open()
        onOpenChanged?(true)
    }

    func retract() {
        guard engine.isOpen else { return }
        engine.retract()
        closedAt = Date()
        onOpenChanged?(false)
    }

    private func beginDrag() {
        engine.dragging = true
        panel.ignoresMouseEvents = true // let drop targets underneath receive the drop
    }

    /// Click = copy: file URL (Finder / chat apps) + image data (editors, browsers).
    private func copy(_ item: ScreenshotItem) {
        guard FileManager.default.fileExists(atPath: item.url.path) else { store.remove(item); return }
        let pb = NSPasteboard.general
        pb.clearContents()
        var objects: [NSPasteboardWriting] = [item.url as NSURL]
        if let img = NSImage(contentsOf: item.url) { objects.append(img) }
        pb.writeObjects(objects)
        pb.setString("1", forType: ClipboardMonitor.selfType)
    }
}
