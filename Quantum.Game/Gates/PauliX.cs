using Quantum.Qubits;

namespace Quantum.Gates;

/// <summary>
/// Pauli-X (quantum NOT): swaps |0> and |1>.
/// X(alpha|0> + beta|1>) = beta|0> + alpha|1>.
/// </summary>
public sealed class PauliX : IGate
{
    public static PauliX Instance { get; } = new();

    public Qubit Apply(Qubit qubit) =>
        new(qubit.Amplitude1, qubit.Amplitude0, normalize: false);
}
