using Quantum.Amplitudes;
using Quantum.Gates;

namespace Quantum.Qubits;

/// <summary>
/// A single qubit |ψ⟩ = α|0⟩ + β|1⟩ with complex amplitudes α and β.
/// Amplitudes stay normalized so |α|² + |β|² = 1.
/// </summary>
public sealed class Qubit : IQubit
{
    private static readonly Random SharedRandom = new();

    public Complex Amplitude0 { get; private set; }
    public Complex Amplitude1 { get; private set; }

    public double Probability0 => Amplitude0.MagnitudeSquared;
    public double Probability1 => Amplitude1.MagnitudeSquared;

    public Qubit(Complex amplitude0, Complex amplitude1, bool normalize = true)
    {
        Amplitude0 = amplitude0;
        Amplitude1 = amplitude1;

        if (normalize)
        {
            NormalizeInPlace();
        }
        else
        {
            EnsureNormalizedOrThrow();
        }
    }

    public static Qubit Zero => new(Complex.One, Complex.Zero, normalize: false);
    public static Qubit One => new(Complex.Zero, Complex.One, normalize: false);

    /// <summary>Equal superposition (|0⟩ + |1⟩) / √2.</summary>
    public static Qubit Plus
    {
        get
        {
            var amp = Math.Sqrt(0.5);
            return new Qubit(new Complex(amp), new Complex(amp), normalize: false);
        }
    }

    /// <summary>Equal superposition (|0⟩ - |1⟩) / √2.</summary>
    public static Qubit Minus
    {
        get
        {
            var amp = Math.Sqrt(0.5);
            return new Qubit(new Complex(amp), new Complex(-amp), normalize: false);
        }
    }

    public Qubit Apply(IGate gate) => gate.Apply(this);

    /// <summary>
    /// Measure in the computational basis (Born rule), then collapse in place to |0⟩ or |1⟩.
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

    private void EnsureNormalizedOrThrow()
    {
        var normSquared = Amplitude0.MagnitudeSquared + Amplitude1.MagnitudeSquared;
        if (Math.Abs(normSquared - 1.0) > 1e-9)
        {
            throw new ArgumentException(
                $"Qubit amplitudes must satisfy |α|² + |β|² = 1 (got {normSquared}).");
        }
    }

    public override string ToString() =>
        $"({Amplitude0})|0⟩ + ({Amplitude1})|1⟩";
}
