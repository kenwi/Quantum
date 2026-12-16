using Quantum.Qubits;

namespace Quantum.Gates;

/// <summary>
/// Pauli-Z: flips the sign of |1>.
/// Z(alpha|0> + beta|1>) = alpha|0> - beta|1>.
/// On |+> this is a phase flip to |-&gt;. The Born columns stay equal.
/// </summary>
public sealed class PauliZ : IGate
{
    public static PauliZ Instance { get; } = new();

    public Qubit Apply(Qubit qubit) =>
        new(qubit.Amplitude0, -qubit.Amplitude1, normalize: false);
}
