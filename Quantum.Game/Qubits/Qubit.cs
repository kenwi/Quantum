using Quantum.Amplitudes;
using Quantum.Gates;

namespace Quantum.Qubits;

/// <summary>
/// A single qubit |psi> = alpha|0> + beta|1> with complex amplitudes alpha and beta.
/// Amplitudes stay normalized so |alpha|² + |beta|² = 1.
/// </summary>
public sealed class Qubit : IQubit
{
    private static readonly Random SharedRandom = new();

    public Complex Amplitude0 { get; private set; }
    public Complex Amplitude1 { get; private set; }

    public double Probability0 => Amplitude0.MagnitudeSquared;
    public double Probability1 => Amplitude1.MagnitudeSquared;

    /// <param name="normalize">
    /// When true, divide by the norm. The default is false so <c>new Qubit(1, 1)</c> is rejected
    /// instead of quietly becoming |+>. Use <see cref="Normalized"/> when that rescale is intended.
    /// </param>
    public Qubit(Complex amplitude0, Complex amplitude1, bool normalize = false)
    {
        Amplitude0 = amplitude0;
        Amplitude1 = amplitude1;

        if (normalize)
        {
            NormalizeInPlace();
        }
        else
        {
            // Unitary gates are exact in algebra but a few ulps off in double.
            // Snap that drift; reject states that are not already a unit vector.
            double normSquared = Amplitude0.MagnitudeSquared + Amplitude1.MagnitudeSquared;
            if (Math.Abs(normSquared - 1.0) <= 1e-8)
            {
                if (Math.Abs(normSquared - 1.0) > 1e-15)
                {
                    NormalizeInPlace();
                }
            }
            else
            {
                throw new ArgumentException(
                    $"Qubit amplitudes must satisfy |alpha|² + |beta|² = 1 (got {normSquared}).");
            }
        }
    }

    /// <summary>Divide by the norm on purpose. This is the explicit form of a rescaled state.</summary>
    public static Qubit Normalized(Complex amplitude0, Complex amplitude1) =>
        new(amplitude0, amplitude1, normalize: true);

    public static Qubit Zero => new(Complex.One, Complex.Zero, normalize: false);
    public static Qubit One => new(Complex.Zero, Complex.One, normalize: false);

    /// <summary>Equal superposition (|0> + |1>) / sqrt(2).</summary>
    public static Qubit Plus
    {
        get
        {
            var amp = Math.Sqrt(0.5);
            return new Qubit(new Complex(amp), new Complex(amp), normalize: false);
        }
    }

    /// <summary>Equal superposition (|0> + i|1>) / sqrt(2). Bloch arrow on +Y.</summary>
    public static Qubit PlusI
    {
        get
        {
            var amp = Math.Sqrt(0.5);
            return new Qubit(new Complex(amp), new Complex(0, amp), normalize: false);
        }
    }

    /// <summary>P(0)=0.75, P(1)=0.25. The arrow sits between the north pole and the equator.</summary>
    public static Qubit ThreeToOne => FromBloch(2.0 * Math.Acos(Math.Sqrt(0.75)), 0);

    /// <summary>Equal superposition (|0> - |1>) / sqrt(2).</summary>
    public static Qubit Minus
    {
        get
        {
            var amp = Math.Sqrt(0.5);
            return new Qubit(new Complex(amp), new Complex(-amp), normalize: false);
        }
    }

    public Qubit Apply(IGate gate) => gate.Apply(this);

    /// <summary>Chance of the plus outcome, |&lt;+|psi&gt;|^2.</summary>
    public double ProbabilityPlus
    {
        get
        {
            Complex overlap = (Amplitude0 + Amplitude1) * Math.Sqrt(0.5);
            return overlap.MagnitudeSquared;
        }
    }

    /// <summary>Multiply both amplitudes by a unit complex number. The Bloch arrow does not move.</summary>
    public Qubit WithGlobalPhase(Complex factor) =>
        new(Amplitude0 * factor, Amplitude1 * factor, normalize: false);

    /// <summary>
    /// Pure state on the Bloch sphere:
    /// |psi> = cos(theta/2)|0> + e^(i phi) sin(theta/2)|1>,
    /// with theta in [0, pi] and phi in (-pi, pi] (or any real, wrapped).
    /// </summary>
    public static Qubit FromBloch(double theta, double phi)
    {
        theta = Math.Clamp(theta, 0.0, Math.PI);
        double half = theta * 0.5;
        double c = Math.Cos(half);
        double s = Math.Sin(half);
        // Poles have no azimuth. Snap the floating remnant so |1> does not keep a 1e-16 alpha.
        const double poleSnap = 1e-12;
        if (c < poleSnap)
        {
            c = 0;
        }

        if (s < poleSnap)
        {
            s = 0;
        }

        if (s == 0)
        {
            return new Qubit(Complex.One, Complex.Zero, normalize: false);
        }

        if (c == 0)
        {
            return new Qubit(Complex.Zero, Complex.One, normalize: false);
        }

        return new Qubit(
            new Complex(c),
            new Complex(s * Math.Cos(phi), s * Math.Sin(phi)),
            normalize: false);
    }

    /// <summary>
    /// Bloch polar angle theta in [0, pi] and azimuth phi = arg(alpha* beta) in (-pi, pi].
    /// phiDefined is false at the poles, where that argument is undefined.
    /// -pi and +pi are the same ray; the reported value is +pi.
    /// </summary>
    public void GetBlochAngles(out double theta, out double phi, out bool phiDefined)
    {
        double z = Probability0 - Probability1;
        z = Math.Clamp(z, -1.0, 1.0);
        theta = Math.Acos(z);

        double sinTheta = Math.Sqrt(Math.Max(0.0, 1.0 - z * z));
        if (sinTheta < 1e-8)
        {
            phi = 0;
            phiDefined = false;
            return;
        }

        Complex a = Amplitude0;
        Complex b = Amplitude1;
        double xr = a.Real * b.Real + a.Imaginary * b.Imaginary;
        double yr = a.Real * b.Imaginary - a.Imaginary * b.Real;
        phi = Math.Atan2(yr, xr);
        if (phi <= -Math.PI + 1e-8)
        {
            phi = Math.PI;
        }

        phiDefined = true;
    }

    /// <summary>
    /// Measure in the computational basis (Born rule), then collapse in place to |0> or |1>.
    /// </summary>
    /// <returns>0 or 1</returns>
    public int Measure(Random? random = null)
    {
        random ??= SharedRandom;
        var outcome = random.NextDouble() < Probability0 ? 0 : 1;

        (Amplitude0, Amplitude1) = outcome switch
        {
            0 => (Complex.One, Complex.Zero),
            _ => (Complex.Zero, Complex.One)
        };

        return outcome;
    }

    public Qubit Clone() => new(Amplitude0, Amplitude1, normalize: false);

    private void NormalizeInPlace()
    {
        var normSquared = Amplitude0.MagnitudeSquared + Amplitude1.MagnitudeSquared;
        if (normSquared <= 0.0)
        {
            throw new InvalidOperationException("Cannot normalize a zero-amplitude qubit.");
        }

        var norm = Math.Sqrt(normSquared);
        Amplitude0 /= norm;
        Amplitude1 /= norm;
    }

    public override string ToString() =>
        $"({Amplitude0})|0> + ({Amplitude1})|1>";
}
