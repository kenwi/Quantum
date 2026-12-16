using Quantum.Amplitudes;
using Quantum.Qubits;

namespace Quantum.Gates;

/// <summary>
/// Pauli-Y. Y|0> = i|1> and Y|1> = -i|0>.
/// The factor i on a single amplitude is a global phase, so the Bloch arrow
/// of Y|0> is the same as sure |1>. It does not land on the green axis.
/// </summary>
public sealed class PauliY : IGate
{
    public static PauliY Instance { get; } = new();

    public Qubit Apply(Qubit qubit)
    {
        Complex alpha = qubit.Amplitude0;
        Complex beta = qubit.Amplitude1;
        // (-i * beta, i * alpha)
        var next0 = new Complex(beta.Imaginary, -beta.Real);
        var next1 = new Complex(-alpha.Imaginary, alpha.Real);
        return new Qubit(next0, next1, normalize: false);
    }
}
