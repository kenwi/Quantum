using Quantum.Amplitudes;

namespace Quantum.Qubits;

/// <summary>
/// Read-only view of a single qubit |psi> = alpha|0> + beta|1>.
/// </summary>
public interface IQubit
{
    Complex Amplitude0 { get; }
    Complex Amplitude1 { get; }

    /// <summary>Born probability of measuring |0>: |alpha|²</summary>
    double Probability0 { get; }

    /// <summary>Born probability of measuring |1>: |beta|²</summary>
    double Probability1 { get; }
}
