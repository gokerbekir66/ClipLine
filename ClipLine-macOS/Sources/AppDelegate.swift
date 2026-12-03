import AppKit
import SwiftUI

final class AppDelegate: NSObject, NSApplicationDelegate {
    private let settings = AppSettings()
    private lazy var store = ScreenshotStore(settings: settings)
    private var watcher: ScreenshotWatcher!
    private var clipboard: ClipboardMonitor!
    private var tab: EdgeTabPanel!
    private var line: ClotheslineController!
    private var statusItem: NSStatusItem!
    private var settingsWindow: NSWindow?
    private var updateTimer: Timer?

    func applicationDidFinishLaunching(_ notification: Notification) {
        Loc.set(settings.data.language)
        NSApp.appearance = settings.data.theme.appearance

        // single instance
        let me = Bundle.main.bundleIdentifier ?? "com.gkrstudio.clipline"
        if NSRunningApplication.runningApplications(withBundleIdentifier: me).count > 1 {
            let a = NSAlert()
            a.messageText = Loc.t("AlreadyRunning")
            a.runModal()
            NSApp.terminate(nil)
            return
        }

        clipboard = ClipboardMonitor(settings: settings) { [weak self] url in self?.store.add(url, isClip: true) }
        tab = EdgeTabPanel(settings: settings)
        line = ClotheslineController(store: store, settings: settings, clipboard: clipboard)
        line.anchorY = { [weak self] in self?.tab.centerY ?? EdgeTabPanel.primaryScreen.visibleFrame.midY }

        tab.onClick = { [weak self] in self?.line.toggle() }
        tab.onHoverOpen = { [weak self] in self?.line.open() }
        tab.onMoved = { [weak self] in self?.line.retract() }
        line.onOpenChanged = { [weak self] open in
            guard let s = self else { return }
            s.tab.setOpen(open)
            // the tab only lives as long as there is something new to look at
            if !open && !s.settings.data.alwaysShowTab { s.tab.conceal() }
        }
        line.onSettings = { [weak self] in self?.showSettings() }
        line.onFolder = { [weak self] in self?.openFolder() }

        store.onAdded = { [weak self] item, animate in
            guard let s = self else { return }
            s.line.engine.added(item, animate: animate)
            if animate && !s.line.isOpen { s.tab.reveal(); s.tab.pulse() }
        }
        store.onRemoved = { [weak self] item in self?.line.engine.removed(item) }

        if settings.data.alwaysShowTab { tab.reveal() }

        watcher = ScreenshotWatcher(
            onCreated: { [weak self] url in DispatchQueue.main.async { self?.store.add(url, isClip: false) } },
            onDeleted: { [weak self] in DispatchQueue.main.async { self?.store.removeMissing() } })
        watcher.restart(settings.data)

        settings.onChange = { [weak self] old in self?.settingsChanged(old) }
        store.loadInitial(ScreenshotWatcher.initialFiles(settings.data))
        buildStatusItem()
        startUpdateChecks()

        if settings.data.firstRun {
            settings.data.firstRun = false
            let a = NSAlert()
            a.messageText = Loc.t("BalloonTitle")
            a.informativeText = Loc.t("BalloonText")
            a.icon = NSApp.applicationIconImage
            NSApp.activate(ignoringOtherApps: true)
            a.runModal()
        }
        if CommandLine.arguments.contains("--open") { line.open() }
    }

    private func settingsChanged(_ old: SettingsData) {
        let new = settings.data
        if new.language != old.language { Loc.set(new.language); buildStatusItem() }
        if new.theme != old.theme { NSApp.appearance = new.theme.appearance }
        if new.watchDesktop != old.watchDesktop || new.customFolder != old.customFolder { watcher.restart(new) }
        if new.maxItems != old.maxItems { store.trim() }
        if new.alwaysShowTab != old.alwaysShowTab {
            if new.alwaysShowTab { tab.reveal() } else if !line.isOpen { tab.conceal() }
        }
        settingsWindow?.title = Loc.t("SetTitle")
    }

    // ---- updates ------------------------------------------------------------

    /// First check 15 s after launch, then every 6 hours (only while "check automatically" is on).
    private func startUpdateChecks() {
        DispatchQueue.main.asyncAfter(deadline: .now() + 15) { [weak self] in self?.autoCheck() }
        updateTimer = Timer.scheduledTimer(withTimeInterval: 6 * 3600, repeats: true) { [weak self] _ in self?.autoCheck() }
    }

    private func autoCheck() { if settings.data.checkUpdates { Updater.shared.check() } }

    @objc private func installUpdate() { Updater.shared.install() }

    // ---- menu bar -----------------------------------------------------------

    private func buildStatusItem() {
        if statusItem == nil {
            statusItem = NSStatusBar.system.statusItem(withLength: NSStatusItem.squareLength)
            let img = NSImage(systemSymbolName: "photo.on.rectangle.angled", accessibilityDescription: "ClipLine")
            img?.isTemplate = true
            statusItem.button?.image = img
            statusItem.button?.target = self
            statusItem.button?.action = #selector(statusClicked)
            statusItem.button?.sendAction(on: [.leftMouseUp, .rightMouseUp])
        }
        statusItem.button?.toolTip = Loc.t("TrayTooltip")
    }

    private func makeMenu() -> NSMenu {
        let m = NSMenu()
        let up = Updater.shared
        if up.updateAvailable, let v = up.latest {
            m.addItem(withTitle: Loc.t("TrayUpdate").replacingOccurrences(of: "{0}", with: v),
                      action: #selector(installUpdate), keyEquivalent: "").target = self
            m.addItem(.separator())
        }
        m.addItem(withTitle: Loc.t("TrayToggle"), action: #selector(toggleLine), keyEquivalent: "").target = self
        m.addItem(withTitle: Loc.t("TrayFolder"), action: #selector(openFolderAction), keyEquivalent: "").target = self
        m.addItem(withTitle: Loc.t("TraySettings"), action: #selector(settingsAction), keyEquivalent: ",").target = self
        m.addItem(.separator())
        m.addItem(withTitle: Loc.t("TrayQuit"), action: #selector(quit), keyEquivalent: "q").target = self
        return m
    }

    /// Left click toggles the line, right click (or ⌃-click) shows the menu.
    @objc private func statusClicked() {
        let e = NSApp.currentEvent
        if e?.type == .rightMouseUp || e?.modifierFlags.contains(.control) == true {
            statusItem.menu = makeMenu()
            statusItem.button?.performClick(nil)
            statusItem.menu = nil
        } else {
            line.toggle()
        }
    }

    @objc private func toggleLine() { line.toggle() }
    @objc private func openFolderAction() { openFolder() }
    @objc private func settingsAction() { showSettings() }
    @objc private func quit() { NSApp.terminate(nil) }

    private func openFolder() {
        let url = settings.data.customFolder.map { URL(fileURLWithPath: $0) } ?? ScreenshotWatcher.screencaptureLocation
        NSWorkspace.shared.open(url)
    }

    // ---- settings window ----------------------------------------------------

    private func showSettings() {
        if let w = settingsWindow {
            NSApp.activate(ignoringOtherApps: true)
            w.makeKeyAndOrderFront(nil)
            return
        }
        let w = NSWindow(contentRect: NSRect(x: 0, y: 0, width: 500, height: 640),
                         styleMask: [.titled, .closable], backing: .buffered, defer: false)
        w.title = Loc.t("SetTitle")
        w.isReleasedWhenClosed = false
        w.contentViewController = NSHostingController(rootView: SettingsView(settings: settings) { [weak w] in w?.close() })
        w.center()
        NotificationCenter.default.addObserver(forName: NSWindow.willCloseNotification, object: w, queue: .main) { [weak self] _ in
            self?.settingsWindow = nil
        }
        settingsWindow = w
        NSApp.activate(ignoringOtherApps: true)
        w.makeKeyAndOrderFront(nil)
    }
}
