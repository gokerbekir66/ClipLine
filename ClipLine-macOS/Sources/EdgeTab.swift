import AppKit
import QuartzCore

/// The small vibrancy tab on the left screen edge: non-activating, floats above everything,
/// can be dragged up/down, hidden until a new screenshot arrives (unless "always show").
final class EdgeTabPanel: NSPanel {
    static let normalWidth: CGFloat = 10
    static let hoverWidth: CGFloat = 15
    static let height: CGFloat = 60
    // the clothesline band (rope 70 pt below its top, 410 pt tall) must stay on screen
    static let minAbove: CGFloat = 70
    static let minBelow: CGFloat = 340

    var onClick: (() -> Void)?
    var onHoverOpen: (() -> Void)?
    var onMoved: (() -> Void)?

    private let settings: AppSettings
    private let tabView: EdgeTabView

    init(settings: AppSettings) {
        self.settings = settings
        tabView = EdgeTabView(frame: NSRect(x: 0, y: 0, width: EdgeTabPanel.normalWidth, height: EdgeTabPanel.height))
        super.init(contentRect: tabView.frame, styleMask: [.borderless, .nonactivatingPanel], backing: .buffered, defer: false)
        isFloatingPanel = true
        level = .statusBar
        collectionBehavior = [.canJoinAllSpaces, .stationary, .fullScreenAuxiliary, .ignoresCycle]
        isOpaque = false
        backgroundColor = .clear
        hasShadow = false
        hidesOnDeactivate = false
        becomesKeyOnlyIfNeeded = true
        contentView = tabView
        tabView.owner = self
        reposition()
        NotificationCenter.default.addObserver(forName: NSApplication.didChangeScreenParametersNotification, object: nil, queue: .main) { [weak self] _ in
            self?.reposition()
        }
    }

    required init?(coder: NSCoder) { fatalError("not used") }

    override var canBecomeKey: Bool { false }

    static var primaryScreen: NSScreen { NSScreen.screens.first ?? NSScreen.main! }

    /// Vertical centre of the tab in screen coordinates (AppKit, y-up) — the rope starts here.
    var centerY: CGFloat {
        let vf = EdgeTabPanel.primaryScreen.visibleFrame
        let pos = settings.data.tabPosition
        let c = (pos > 0 && pos < 1) ? vf.maxY - vf.height * CGFloat(pos) : vf.midY + 40
        return EdgeTabPanel.clampCenter(c)
    }

    static func clampCenter(_ c: CGFloat) -> CGFloat {
        let vf = primaryScreen.visibleFrame
        let hi = vf.maxY - minAbove, lo = vf.minY + minBelow
        return min(max(c, lo), max(lo, hi))
    }

    func reposition() {
        let vf = EdgeTabPanel.primaryScreen.visibleFrame
        setFrame(NSRect(x: vf.minX, y: centerY - EdgeTabPanel.height / 2, width: frame.width, height: EdgeTabPanel.height), display: true)
    }

    func setWidth(_ w: CGFloat) {
        NSAnimationContext.runAnimationGroup { ctx in
            ctx.duration = 0.16
            animator().setFrame(NSRect(x: frame.minX, y: frame.minY, width: w, height: frame.height), display: true)
        }
    }

    // ---- show / hide --------------------------------------------------------

    func reveal() {
        if isVisible && alphaValue > 0.99 { return }
        reposition()
        if !isVisible { alphaValue = 0; orderFrontRegardless() }
        NSAnimationContext.runAnimationGroup { ctx in ctx.duration = 0.35; animator().alphaValue = 1 }
    }

    func conceal() {
        guard isVisible else { return }
        NSAnimationContext.runAnimationGroup({ ctx in ctx.duration = 0.3; animator().alphaValue = 0 }) { [weak self] in
            if let s = self, s.alphaValue < 0.01 { s.orderOut(nil) }
        }
    }

    func setOpen(_ open: Bool) {
        tabView.setArrow(open: open)
        if open { tabView.setPulse(false) }
    }

    func pulse() { tabView.setPulse(true) }

    // ---- interaction (called by EdgeTabView) --------------------------------

    fileprivate var pressY: CGFloat = 0
    fileprivate var pressOriginY: CGFloat = 0
    fileprivate var dragging = false
    private var hoverWork: DispatchWorkItem?

    fileprivate func mouseEntered() {
        setWidth(EdgeTabPanel.hoverWidth)
        guard settings.data.openOnHover else { return }
        let w = DispatchWorkItem { [weak self] in
            guard let s = self, !s.dragging, !s.pressed else { return }
            s.hoverOpenedAt = Date()
            s.onHoverOpen?()
        }
        hoverWork = w
        DispatchQueue.main.asyncAfter(deadline: .now() + 0.28, execute: w)
    }

    fileprivate func mouseExited() {
        setWidth(EdgeTabPanel.normalWidth)
        hoverWork?.cancel()
    }

    fileprivate var pressed = false
    private var hoverOpenedAt = Date.distantPast

    fileprivate func mouseDown() {
        pressed = true
        hoverWork?.cancel()
        pressY = NSEvent.mouseLocation.y
        pressOriginY = frame.minY
        dragging = false
    }

    fileprivate func mouseDragged() {
        let dy = NSEvent.mouseLocation.y - pressY
        if !dragging && abs(dy) > 4 { dragging = true; hoverWork?.cancel(); NSCursor.resizeUpDown.set() }
        guard dragging else { return }
        let c = EdgeTabPanel.clampCenter(pressOriginY + dy + EdgeTabPanel.height / 2)
        setFrameOrigin(NSPoint(x: frame.minX, y: c - EdgeTabPanel.height / 2))
    }

    fileprivate func mouseUp() {
        pressed = false
        hoverWork?.cancel()
        NSCursor.arrow.set()
        if dragging {
            dragging = false
            let vf = EdgeTabPanel.primaryScreen.visibleFrame
            let center = frame.midY
            settings.data.tabPosition = Double((vf.maxY - center) / vf.height)
            onMoved?()
        } else {
            onClick?()
        }
    }
}

/// Vibrancy background + chevron + "new screenshot" dot.
final class EdgeTabView: NSVisualEffectView {
    weak var owner: EdgeTabPanel?
    private let arrow = CAShapeLayer()
    private let dot = CALayer()

    override init(frame: NSRect) {
        super.init(frame: frame)
        material = .hudWindow
        blendingMode = .behindWindow
        state = .active
        wantsLayer = true
        layer?.cornerRadius = 6
        layer?.maskedCorners = [.layerMaxXMinYCorner, .layerMaxXMaxYCorner]
        layer?.borderWidth = 0.5
        layer?.borderColor = NSColor.white.withAlphaComponent(0.35).cgColor
        autoresizingMask = [.width, .height]

        let p = CGMutablePath()
        p.move(to: CGPoint(x: 0, y: 7))
        p.addLine(to: CGPoint(x: 3, y: 3.5))
        p.addLine(to: CGPoint(x: 0, y: 0))
        arrow.path = p
        arrow.bounds = CGRect(x: 0, y: 0, width: 3, height: 7)
        arrow.strokeColor = NSColor.white.withAlphaComponent(0.95).cgColor
        arrow.fillColor = nil
        arrow.lineWidth = 1.5
        arrow.lineCap = .round
        arrow.lineJoin = .round
        layer?.addSublayer(arrow)

        dot.backgroundColor = NSColor(red: 0.35, green: 0.78, blue: 0.98, alpha: 1).cgColor
        dot.bounds = CGRect(x: 0, y: 0, width: 4, height: 4)
        dot.cornerRadius = 2
        dot.opacity = 0
        layer?.addSublayer(dot)
    }

    required init?(coder: NSCoder) { fatalError() }

    override func layout() {
        super.layout()
        CATransaction.begin()
        CATransaction.setDisableActions(true)
        arrow.position = CGPoint(x: bounds.midX - 0.5, y: bounds.midY)
        dot.position = CGPoint(x: bounds.midX - 0.5, y: bounds.maxY - 8)
        CATransaction.commit()
    }

    func setArrow(open: Bool) {
        let a = CASpringAnimation(keyPath: "transform.rotation.z")
        a.fromValue = arrow.presentation()?.value(forKeyPath: "transform.rotation.z") ?? 0
        a.toValue = open ? Double.pi : 0
        a.damping = 14
        a.duration = a.settlingDuration
        arrow.setValue(open ? Double.pi : 0, forKeyPath: "transform.rotation.z")
        arrow.add(a, forKey: "rot")
    }

    func setPulse(_ on: Bool) {
        dot.removeAllAnimations()
        guard on else { dot.opacity = 0; return }
        dot.opacity = 1
        let a = CABasicAnimation(keyPath: "opacity")
        a.fromValue = 1; a.toValue = 0.25; a.duration = 0.7
        a.autoreverses = true; a.repeatCount = .infinity
        dot.add(a, forKey: "pulse")
    }

    override func updateTrackingAreas() {
        super.updateTrackingAreas()
        trackingAreas.forEach(removeTrackingArea)
        addTrackingArea(NSTrackingArea(rect: bounds, options: [.mouseEnteredAndExited, .activeAlways, .inVisibleRect], owner: self))
    }

    override func acceptsFirstMouse(for event: NSEvent?) -> Bool { true }
    override func resetCursorRects() { addCursorRect(bounds, cursor: .pointingHand) }
    override func mouseEntered(with event: NSEvent) { owner?.mouseEntered() }
    override func mouseExited(with event: NSEvent) { owner?.mouseExited() }
    override func mouseDown(with event: NSEvent) { owner?.mouseDown() }
    override func mouseDragged(with event: NSEvent) { owner?.mouseDragged() }
    override func mouseUp(with event: NSEvent) { owner?.mouseUp() }
}
