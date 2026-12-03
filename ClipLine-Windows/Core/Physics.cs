using System;

namespace ClipLine.Core;

// ---------------------------------------------------------------------------
// ClipLine physics. The macOS port (ClipLine-macOS/Sources/Physics.swift) uses
// exactly the same constants and formulas — keep both files in sync.
// ---------------------------------------------------------------------------

/// <summary>Damped harmonic spring (semi-implicit Euler with sub-steps).</summary>
public sealed class Spring
{
    public double Value, Velocity, Target;

    public Spring(double value = 0) { Value = Target = value; }

    public void Step(double dt, double stiffness, double damping)
    {
        const int n = 4;
        double h = dt / n;
        for (int i = 0; i < n; i++)
        {
            double a = stiffness * (Target - Value) - damping * Velocity;
            Velocity += a * h;
            Value += Velocity * h;
        }
    }

    /// <summary>Damping coefficient for a damping ratio ζ (1 = critical).</summary>
    public static double Damping(double stiffness, double zeta) => 2 * Math.Sqrt(stiffness) * zeta;
}

/// <summary>Non-linear damped pendulum: θ'' = −ω0²·sinθ − 2ζω0·θ' + drive.</summary>
public sealed class Pendulum
{
    public double Theta, Omega;
    public double W0 = 2 * Math.PI * 0.85;
    public double Zeta = 0.09;

    public void Step(double dt, double drive)
    {
        const int n = 4;
        double h = dt / n;
        for (int i = 0; i < n; i++)
        {
            double a = -W0 * W0 * Math.Sin(Theta) - 2 * Zeta * W0 * Omega + drive;
            Omega += a * h;
            Theta += Omega * h;
        }
        Theta = Math.Clamp(Theta, -0.75, 0.75);
    }
}

public static class Wind
{
    /// <summary>(rope amplitude px, card swing amplitude rad, time scale).</summary>
    public static (double ropeAmp, double swing, double speed) Params(WindLevel level) => level switch
    {
        WindLevel.Off => (0.0, 0.0, 1.0),
        WindLevel.Light => (3.5, 0.035, 0.8),
        _ => (8.0, 0.085, 1.0)
    };

    /// <summary>Slow gust envelope in [0.3, 1].</summary>
    public static double Gust(double t) => 0.65 + 0.35 * Math.Sin(t * 0.31) * Math.Sin(t * 0.17 + 1.0);

    /// <summary>Quasi-random swing signal (sum of incommensurate sines) for one card.</summary>
    public static double Swing(double t, double phase) =>
        (0.55 * Math.Sin(1.15 * t + phase) +
         0.30 * Math.Sin(2.35 * t + phase * 1.7) +
         0.15 * Math.Sin(3.90 * t + phase * 2.3)) * Gust(t);
}

/// <summary>
/// The rope: catenary rest shape + 4 standing-wave modes (damped oscillators driven by wind)
/// + a travelling ripple. y(u) = y0 + sag·catenary(u) + Σ a_k·sin(kπu) + ripple.
/// </summary>
public sealed class RopeSim
{
    public const int Modes = 4;
    public const double Omega1 = 2 * Math.PI * 1.1;
    public const double Zeta = 0.06;
    public const double CatenaryA = 1.2;

    private readonly double[] _a = new double[Modes];
    private readonly double[] _v = new double[Modes];

    public double Time;
    public double WindAmp;

    public void Step(double dt)
    {
        Time += dt;
        double gust = Wind.Gust(Time);
        const int n = 2;
        double h = dt / n;
        for (int s = 0; s < n; s++)
        {
            for (int k = 0; k < Modes; k++)
            {
                double kk = k + 1;
                double w = Omega1 * Math.Pow(kk, 0.85);
                double target = WindAmp / kk *
                                (0.6 * Math.Sin(0.8 * Time + 1.7 * kk) +
                                 0.3 * Math.Sin(2.1 * Time + 0.9 * kk) +
                                 0.15 * Math.Sin(3.7 * Time + 2.3 * kk)) * gust;
                double acc = w * w * (target - _a[k]) - 2 * Zeta * w * _v[k];
                _v[k] += acc * h;
                _a[k] += _v[k] * h;
            }
        }
    }

    /// <summary>Pluck the rope at u∈[0,1] (positive = downward).</summary>
    public void Impulse(double u, double strength)
    {
        for (int k = 0; k < Modes; k++)
            _v[k] += strength * Math.Sin((k + 1) * Math.PI * u) / (k + 1);
    }

    /// <summary>Dynamic vertical offset at normalised position u and absolute x.</summary>
    public double Offset(double u, double x)
    {
        double y = 0;
        for (int k = 0; k < Modes; k++) y += _a[k] * Math.Sin((k + 1) * Math.PI * u);
        y += WindAmp * 0.25 * Math.Sin(x / 90.0 - Time * 2.4) * Math.Sin(Math.PI * u);
        return y;
    }

    /// <summary>Normalised catenary sag shape: 0 at both ends, 1 in the middle.</summary>
    public static double Catenary(double u)
    {
        double c = Math.Cosh(CatenaryA);
        return 1 - (Math.Cosh(CatenaryA * (2 * u - 1)) - 1) / (c - 1);
    }
}

public static class Deploy
{
    /// <summary>Spring stiffness for opening (under-damped, ζ=0.62) and closing (critical).</summary>
    public static (double open, double close) Stiffness(DeploySpeed s) => s switch
    {
        DeploySpeed.Slow => (18.0, 35.0),
        DeploySpeed.Fast => (95.0, 150.0),
        _ => (38.0, 70.0)
    };
}
