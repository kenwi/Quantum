using Quantum.Amplitudes;

namespace Quantum.Qubits;

/// <summary>
/// Read-only view of a single qubit |ψ⟩ = α|0⟩ + β|1⟩.
/// </summary>
public interface IQubit
{
    Complex Amplitude0 { get; }
    Complex Amplitude1 { get; }

    /// <summary>Born probability of measuring |0⟩: |α|²</summary>
    double Probability0 { get; }

    /// <summary>Born probability of measuring |1⟩: |β|²</summary>
    double Probability1 { get; }
}
