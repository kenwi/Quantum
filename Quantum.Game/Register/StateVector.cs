using Quantum.Amplitudes;
using Quantum.Gates;
using Quantum.Qubits;

namespace Quantum.Register;

/// <summary>
/// Two-qubit state vector of length 4 = 2^n. Index |q0 q1> is q0 * 2 + q1.
/// Product states factor back into two wires. A Bell pair does not.
/// </summary>
public sealed class StateVector
{
    private readonly Complex[] _amplitudes;

    public StateVector(Complex a00, Complex a01, Complex a10, Complex a11)
    {
        _amplitudes = [a00, a01, a10, a11];
        double norm = 0;
        foreach (Complex amplitude in _amplitudes)
        {
            norm += amplitude.MagnitudeSquared;
        }

        if (Math.Abs(norm - 1.0) > 1e-8)
        {
            throw new ArgumentException($"State vector must be normalized (got {norm}).");
        }

        if (Math.Abs(norm - 1.0) > 1e-15)
        {
            double scale = Math.Sqrt(norm);
            for (int i = 0; i < 4; i++)
            {
                _amplitudes[i] /= scale;
            }
        }
    }

    public int QubitCount => 2;

    public int BasisCount => 4;

    public Complex this[int index] => _amplitudes[index];

    public double Probability(int index) => _amplitudes[index].MagnitudeSquared;

    public static StateVector FromProduct(Qubit q0, Qubit q1) =>
        new(
            q0.Amplitude0 * q1.Amplitude0,
            q0.Amplitude0 * q1.Amplitude1,
            q0.Amplitude1 * q1.Amplitude0,
            q0.Amplitude1 * q1.Amplitude1);

    /// <summary>(|00> + |11>) / sqrt(2).</summary>
    public static StateVector Bell
    {
        get
        {
            double amp = Math.Sqrt(0.5);
            return new StateVector(new Complex(amp), Complex.Zero, Complex.Zero, new Complex(amp));
        }
    }

    public StateVector Clone() =>
        new(_amplitudes[0], _amplitudes[1], _amplitudes[2], _amplitudes[3]);

    public void Swap(int i, int j) =>
        (_amplitudes[i], _amplitudes[j]) = (_amplitudes[j], _amplitudes[i]);

    public void MultiplyGlobal(Complex factor)
    {
        for (int i = 0; i < 4; i++)
        {
            _amplitudes[i] *= factor;
        }
    }

    public void Apply(int wire, IGate gate)
    {
        if (wire == 0)
        {
            ApplyPair(gate, 0, 2);
            ApplyPair(gate, 1, 3);
        }
        else if (wire == 1)
        {
            ApplyPair(gate, 0, 1);
            ApplyPair(gate, 2, 3);
        }
        else
        {
            throw new ArgumentOutOfRangeException(nameof(wire));
        }
    }

    /// <summary>
    /// Measure one wire and collapse the vector. Returns 0 or 1.
    /// </summary>
    public int Measure(int wire, Random random)
    {
        double p0 = Marginal(wire, 0);
        int outcome = random.NextDouble() < p0 ? 0 : 1;
        Collapse(wire, outcome);
        return outcome;
    }

    public double Marginal(int wire, int bit)
    {
        if (wire == 0)
        {
            return bit == 0
                ? Probability(0) + Probability(1)
                : Probability(2) + Probability(3);
        }

        return bit == 0
            ? Probability(0) + Probability(2)
            : Probability(1) + Probability(3);
    }

    /// <summary>
    /// Reduced Bloch vector of one wire. Length is 1 for a product factor and 0 for a Bell wire.
    /// </summary>
    public (double P0, double P1, double X, double Y, double Z) Reduced(int wire)
    {
        Complex r01 = wire == 0
            ? _amplitudes[0] * _amplitudes[2].Conjugate + _amplitudes[1] * _amplitudes[3].Conjugate
            : _amplitudes[0] * _amplitudes[1].Conjugate + _amplitudes[2] * _amplitudes[3].Conjugate;
        double p0 = Marginal(wire, 0);
        double p1 = Marginal(wire, 1);
        return (p0, p1, 2 * r01.Real, 2 * r01.Imaginary, p0 - p1);
    }

    public bool TryProduct(out Qubit q0, out Qubit q1)
    {
        Complex det = _amplitudes[0] * _amplitudes[3] - _amplitudes[1] * _amplitudes[2];
        if (det.MagnitudeSquared > 1e-8)
        {
            q0 = Qubit.Zero;
            q1 = Qubit.Zero;
            return false;
        }

        double w0 = Probability(0) + Probability(1);
        if (w0 < 1e-10)
        {
            q0 = Qubit.One;
            q1 = Qubit.Normalized(_amplitudes[2], _amplitudes[3]);
            return true;
        }

        if (w0 > 1.0 - 1e-10)
        {
            q0 = Qubit.Zero;
            q1 = Qubit.Normalized(_amplitudes[0], _amplitudes[1]);
            return true;
        }

        Complex ratio = _amplitudes[0].MagnitudeSquared > 1e-12
            ? Divide(_amplitudes[2], _amplitudes[0])
            : Divide(_amplitudes[3], _amplitudes[1]);
        double a0 = Math.Sqrt(w0);
        Complex alpha1 = ratio * a0;
        q0 = Qubit.Normalized(new Complex(a0), alpha1);
        q1 = Qubit.Normalized(Divide(_amplitudes[0], q0.Amplitude0), Divide(_amplitudes[1], q0.Amplitude0));
        return true;
    }

    private void ApplyPair(IGate gate, int i0, int i1)
    {
        Complex a = _amplitudes[i0];
        Complex b = _amplitudes[i1];
        double normSquared = a.MagnitudeSquared + b.MagnitudeSquared;
        if (normSquared < 1e-18)
        {
            return;
        }

        double norm = Math.Sqrt(normSquared);
        Qubit scaled = new(a / norm, b / norm, normalize: false);
        Qubit applied = gate.Apply(scaled);
        _amplitudes[i0] = applied.Amplitude0 * norm;
        _amplitudes[i1] = applied.Amplitude1 * norm;
    }

    private void Collapse(int wire, int outcome)
    {
        double p = Marginal(wire, outcome);
        if (p < 1e-15)
        {
            throw new InvalidOperationException("Cannot collapse onto a zero-probability outcome.");
        }

        double scale = 1.0 / Math.Sqrt(p);
        for (int i = 0; i < 4; i++)
        {
            int bit = wire == 0 ? i / 2 : i % 2;
            _amplitudes[i] = bit == outcome ? _amplitudes[i] * scale : Complex.Zero;
        }
    }

    private static Complex Divide(Complex left, Complex right)
    {
        double n = right.MagnitudeSquared;
        if (n < 1e-18)
        {
            return Complex.Zero;
        }

        return new Complex(
            (left.Real * right.Real + left.Imaginary * right.Imaginary) / n,
            (left.Imaginary * right.Real - left.Real * right.Imaginary) / n);
    }
}
