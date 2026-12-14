using Quantum.Qubits;

namespace Quantum.Gates;

/// <summary>
/// Hadamard gate: creates (or undoes) equal superposition.
/// H|0> = (|0> + |1>) / sqrt(2)
/// H|1> = (|0> - |1>) / sqrt(2)
/// H(alpha|0> + beta|1>) = ((alpha+beta)/sqrt(2))|0> + ((alpha-beta)/sqrt(2))|1>
/// </summary>
public sealed class Hadamard : IGate
{
    private static readonly double InvSqrt2 = Math.Sqrt(0.5);

    public static Hadamard Instance { get; } = new();

    public Qubit Apply(Qubit qubit)
    {
        var alpha = qubit.Amplitude0;
        var beta = qubit.Amplitude1;

        return new Qubit(
            (alpha + beta) * InvSqrt2,
            (alpha - beta) * InvSqrt2,
            normalize: false);
    }
}
