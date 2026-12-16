using Quantum.Amplitudes;
using Quantum.Qubits;

namespace Quantum.Gates;

/// <summary>
/// Quarter-turn around Z. S|1> = i|1>, and S then S is Z.
/// </summary>
public sealed class PhaseS : IGate
{
    public static PhaseS Instance { get; } = new();

    public Qubit Apply(Qubit qubit) =>
        new(qubit.Amplitude0, qubit.Amplitude1 * new Complex(0, 1), normalize: false);
}
