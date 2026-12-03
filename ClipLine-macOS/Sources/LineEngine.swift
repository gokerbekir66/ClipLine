import AppKit
import SwiftUI

// Layout constants — identical to ClipLine-Windows/UI/ClotheslineWindow.xaml.cs and HangingCard.cs
let kRopeY0: Double = 70
let kStartX: Double = 118
let kSpacing: Double = 186
let kCardWidth: Double = 156
let kPegGrip: Double = 15
let kBandHeight: Double = 410
let kSegments = 72

/// Physics state of one hanging card.
final class CardPhys {
    let pend = Pendulum()
    let drop = Spring()        // vertical offset (drop-in / copy hop / fall-off)
    let hover = Spring(1)      // scale
    let fade = Spring()        // opacity 0..1
    var slot: Double = 0
    let phase: Double
    var landed = false
    var removing = false
    var x: Double = 0, y: Double = 0, angle: Double = 0, alpha: Double = 0
    var hasPrev = false, prevX = 0.0, prevVx = 0.0
    var hovered = false
    var calm = false   // wind "Off": no kicks, strongly damped pendulum
    var toastStart: Date?
    var onLanded: ((CardPhys) -> Void)?

    init(phase: Double) { self.phase = phase }

    func step(dt: Double, t: Double, x: Double, ropeY: Double, slope: Double, swingAmp: Double, alpha globalAlpha: Double) {
        self.x = x
        if !hasPrev { prevX = x; prevVx = 0; hasPrev = true }
        let vx = (x - prevX) / dt
        let ax = min(max((vx - prevVx) / dt, -6000), 6000)
        prevX = x; prevVx = vx

        let w0sq = pend.w0 * pend.w0
        calm = swingAmp <= 0
        pend.zeta = calm ? 0.85 : 0.09
        var drive = calm ? 0 : w0sq * swingAmp * (Wind.swing(t, phase) + 0.35) - ax / 170.0
        if hovered && !calm { drive += w0sq * 0.03 * sin(t * 5.5) }
        pend.step(dt, drive: drive)

        drop.step(dt, stiffness: 140, damping: Spring.damping(140, 0.32))
        hover.step(dt, stiffness: 260, damping: Spring.damping(260, 0.6))
        fade.step(dt, stiffness: 60, damping: Spring.damping(60, 1.0))

        if !landed && drop.value > -6 { landed = true; onLanded?(self) }

        y = ropeY - kPegGrip + drop.value
        angle = pend.theta + atan(slope) * 0.75
        alpha = min(max(fade.value, 0), 1) * globalAlpha
    }

    func hop() {
        drop.velocity -= 230
        if !calm { pend.omega += pend.theta >= 0 ? 0.9 : -0.9 }
        toastStart = Date()
    }
}

struct LeavingCard: Identifiable {
    let item: ScreenshotItem
    let phys: CardPhys
    var id: UUID { item.id }
}

/// 60 FPS simulation of the rope and all cards. SwiftUI re-renders from it every frame.
final class LineEngine: ObservableObject {
    @Published private(set) var frame = 0

    let settings: AppSettings
    let store: ScreenshotStore
    private(set) var cards: [UUID: CardPhys] = [:]
    private(set) var leaving: [LeavingCard] = []
    let rope = RopeSim()
    let deploy = Spring()

    private(set) var isOpen = false
    var width: Double = 1440
    var scrollTarget: Double = 0
    private(set) var scroll: Double = 0, time: Double = 0, reach: Double = 1, sag: Double = 0, p: Double = 0
    private(set) var ropePath = Path()
    private(set) var ropeEndY: Double = kRopeY0

    var dragging = false
    var onFinishedClosing: (() -> Void)?
    var onDragEnded: (() -> Void)?
    var shouldAutoRetract: (() -> Bool)?

    private var timer: Timer?
    private var last: CFTimeInterval = 0
    private var phaseSeed = 0

    init(settings: AppSettings, store: ScreenshotStore) {
        self.settings = settings
        self.store = store
    }

    func phys(_ item: ScreenshotItem) -> CardPhys? { cards[item.id] }

    // ---- store events -------------------------------------------------------

    func added(_ item: ScreenshotItem, animate: Bool) {
        let c = CardPhys(phase: Double(phaseSeed % 17) * 0.93)
        phaseSeed += 1
        c.onLanded = { [weak self] c in
            guard let s = self, s.reach > 1, s.settings.data.wind != .off else { return } // calm mode: no plucks
            s.rope.impulse(min(max(c.x / s.reach, 0), 1), 95)
            c.pend.omega += 1.2
        }
        if animate {
            c.drop.value = -190
            c.fade.target = 1
            scrollTarget = 0
        } else {
            c.landed = true
            c.fade.value = 1; c.fade.target = 1
            c.slot = Double(store.items.firstIndex(of: item) ?? 0)
        }
        cards[item.id] = c
        objectWillChange.send()
    }

    func removed(_ item: ScreenshotItem) {
        guard let c = cards.removeValue(forKey: item.id) else { return }
        guard timer != nil else { objectWillChange.send(); return }
        c.removing = true
        c.fade.target = 0
        c.drop.target = 220
        c.pend.omega += 2
        leaving.append(LeavingCard(item: item, phys: c))
    }

    // ---- open / close -------------------------------------------------------

    func open() {
        isOpen = true
        deploy.target = 1
        if timer == nil {
            deploy.value = 0; deploy.velocity = 0
            cards.values.forEach { $0.hasPrev = false }
        }
        if settings.data.wind != .off { rope.impulse(0.5, 70) } // the "whip"
        start()
    }

    func retract() {
        isOpen = false
        deploy.target = 0
    }

    private func start() {
        guard timer == nil else { return }
        last = CACurrentMediaTime()
        let t = Timer(timeInterval: 1.0 / 60.0, repeats: true) { [weak self] _ in self?.tick() }
        RunLoop.main.add(t, forMode: .common)
        timer = t
    }

    private func stop() {
        timer?.invalidate()
        timer = nil
    }

    // ---- rope shape ---------------------------------------------------------

    func ropeY(_ x: Double) -> Double {
        guard reach > 1 else { return kRopeY0 }
        let u = min(max(x / reach, 0), 1)
        let pc = min(max(p, 0), 1)
        var y = kRopeY0 + sag * RopeSim.catenary(u) + rope.offset(u, x) * pc
        let env = sin(.pi * u)
        for c in cards.values {
            let d = (x - c.x) / 80.0
            if d > -3 && d < 3 { y += 6.5 * exp(-d * d) * env * pc * min(max(c.fade.value, 0), 1) }
        }
        return y
    }

    // ---- frame --------------------------------------------------------------

    private func tick() {
        let now = CACurrentMediaTime()
        let dt = min(max(now - last, 1.0 / 240.0), 1.0 / 20.0)
        last = now

        let wind = Wind.params(settings.data.wind)
        let sdt = dt * wind.speed
        time += sdt

        let k = Deploy.stiffness(settings.data.speed)
        if isOpen { deploy.step(dt, stiffness: k.open, damping: Spring.damping(k.open, 0.62)) }
        else { deploy.step(dt, stiffness: k.close, damping: Spring.damping(k.close, 1.0)) }
        p = deploy.value

        if !isOpen && p < 0.004 && deploy.velocity < 0.5 {
            stop()
            leaving.removeAll()
            onFinishedClosing?()
            return
        }

        if dragging && (NSEvent.pressedMouseButtons & 1) == 0 {
            dragging = false
            onDragEnded?()
        }

        let W = width
        let pc = min(max(p, 0), 1)
        let over = max(0, p - 1)
        reach = max(1, (W - 8) * pc)

        let items = store.items
        let n = items.count
        sag = (24 + Double(min(n, 12)) * 2.2) * pc * (1 - min(0.8, over * 4))
        rope.windAmp = wind.ropeAmp * pc
        rope.step(sdt)

        let maxScroll = max(0, kStartX + Double(n - 1) * kSpacing + kCardWidth - (W - 40))
        scrollTarget = min(max(scrollTarget, 0), maxScroll)
        scroll += (scrollTarget - scroll) * min(1, dt * 12)

        for (i, item) in items.enumerated() {
            guard let c = cards[item.id] else { continue }
            c.slot += (Double(i) - c.slot) * min(1, dt * 9)
            c.x = (kStartX + c.slot * kSpacing - scroll) * pc
        }

        var path = Path()
        for j in 0...kSegments {
            let x = reach * Double(j) / Double(kSegments)
            let pt = CGPoint(x: x, y: ropeY(x))
            if j == 0 { path.move(to: pt) } else { path.addLine(to: pt) }
            if j == kSegments { ropeEndY = pt.y }
        }
        ropePath = path

        let alpha = min(max(p * 1.6 - 0.15, 0), 1)
        let landingAllowed = pc > 0.85
        for item in items {
            guard let c = cards[item.id] else { continue }
            if !landingAllowed && !c.landed { c.alpha = 0; continue }
            let y = ropeY(c.x)
            let slope = (ropeY(c.x + 3) - ropeY(c.x - 3)) / 6
            c.step(dt: dt, t: time, x: c.x, ropeY: y, slope: slope, swingAmp: wind.swing, alpha: alpha)
        }

        leaving = leaving.filter { entry in
            entry.phys.step(dt: dt, t: time, x: entry.phys.x, ropeY: ropeY(entry.phys.x), slope: 0, swingAmp: wind.swing, alpha: alpha)
            return entry.phys.fade.value >= 0.02
        }

        frame &+= 1
    }
}
