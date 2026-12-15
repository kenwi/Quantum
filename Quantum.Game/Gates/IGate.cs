using Quantum.Qubits;

namespace Quantum.Gates;

/// <summary>
/// A single-qubit gate: a unitary map from one qubit state to another.
/// </summary>
public interface IGate
{
    Qubit Apply(Qubit qubit);
}
