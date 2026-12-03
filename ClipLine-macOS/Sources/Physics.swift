import Foundation

// ---------------------------------------------------------------------------
// ClipLine physics. Identical constants and formulas to the Windows build
// (ClipLine-Windows/Core/Physics.cs) — keep both files in sync.
// ---------------------------------------------------------------------------

/// Damped harmonic spring (semi-implicit Euler with sub-steps).
final class Spring {
    var value: Double
    var velocity: Double = 0
    var target: Double

    init(_ value: Double = 0) { self.value = value; self.target = value }

    func step(_ dt: Double, stiffness: Double, damping: Double) {
        let n = 4
        let h = dt / Double(n)
        for _ in 0..<n {
            let a = stiffness * (target - value) - damping * velocity
            velocity += a * h
            value += velocity * h
        }
    }

    /// Damping coefficient for a damping ratio ζ (1 = critical).
    static func damping(_ stiffness: Double, _ zeta: Double) -> Double { 2 * sqrt(stiffness) * zeta }
}

/// Non-linear damped pendulum: θ'' = −ω0²·sinθ − 2ζω0·θ' + drive.
final class Pendulum {
    var theta: Double = 0
    var omega: Double = 0
    var w0: Double = 2 * .pi * 0.85
    var zeta: Double = 0.09

    func step(_ dt: Double, drive: Double) {
        let n = 4
        let h = dt / Double(n)
        for _ in 0..<n {
            let a = -w0 * w0 * sin(theta) - 2 * zeta * w0 * omega + drive
            omega += a * h
            theta += omega * h
        }
        theta = min(max(theta, -0.75), 0.75)
    }
}

enum Wind {
    /// (rope amplitude px, card swing amplitude rad, time scale)
    static func params(_ level: WindLevel) -> (ropeAmp: Double, swing: Double, speed: Double) {
        switch level {
        case .off: return (0, 0, 1)
        case .light: return (3.5, 0.035, 0.8)
        case .medium: return (8, 0.085, 1)
        }
    }

    /// Slow gust envelope in [0.3, 1].
    static func gust(_ t: Double) -> Double { 0.65 + 0.35 * sin(t * 0.31) * sin(t * 0.17 + 1.0) }

    /// Quasi-random swing signal for one card.
    static func swing(_ t: Double, _ phase: Double) -> Double {
        (0.55 * sin(1.15 * t + phase) +
         0.30 * sin(2.35 * t + phase * 1.7) +
         0.15 * sin(3.90 * t + phase * 2.3)) * gust(t)
    }
}

/// Catenary rest shape + 4 standing-wave modes driven by wind + travelling ripple.
final class RopeSim {
    static let modes = 4
    static let omega1 = 2 * Double.pi * 1.1
    static let zeta = 0.06
    static let catenaryA = 1.2

    private var a = [Double](repeating: 0, count: RopeSim.modes)
    private var v = [Double](repeating: 0, count: RopeSim.modes)
    var time: Double = 0
    var windAmp: Double = 0

    func step(_ dt: Double) {
        time += dt
        let g = Wind.gust(time)
        let n = 2
        let h = dt / Double(n)
        for _ in 0..<n {
            for k in 0..<RopeSim.modes {
                let kk = Double(k + 1)
                let w = RopeSim.omega1 * pow(kk, 0.85)
                let target = windAmp / kk *
                    (0.6 * sin(0.8 * time + 1.7 * kk) +
                     0.3 * sin(2.1 * time + 0.9 * kk) +
                     0.15 * sin(3.7 * time + 2.3 * kk)) * g
                let acc = w * w * (target - a[k]) - 2 * RopeSim.zeta * w * v[k]
                v[k] += acc * h
                a[k] += v[k] * h
            }
        }
    }

    /// Pluck the rope at u ∈ [0,1] (positive = downward).
    func impulse(_ u: Double, _ strength: Double) {
        for k in 0..<RopeSim.modes {
            v[k] += strength * sin(Double(k + 1) * .pi * u) / Double(k + 1)
        }
    }

    func offset(_ u: Double, _ x: Double) -> Double {
        var y = 0.0
        for k in 0..<RopeSim.modes { y += a[k] * sin(Double(k + 1) * .pi * u) }
        y += windAmp * 0.25 * sin(x / 90.0 - time * 2.4) * sin(.pi * u)
        return y
    }

    /// Normalised catenary sag: 0 at both ends, 1 in the middle.
    static func catenary(_ u: Double) -> Double {
        let c = cosh(catenaryA)
        return 1 - (cosh(catenaryA * (2 * u - 1)) - 1) / (c - 1)
    }
}

enum Deploy {
    /// Spring stiffness for opening (under-damped, ζ=0.62) and closing (critical).
    static func stiffness(_ s: DeploySpeed) -> (open: Double, close: Double) {
        switch s {
        case .slow: return (18, 35)
        case .fast: return (95, 150)
        case .normal: return (38, 70)
        }
    }
}
