using Quantum.Qubits;

namespace Quantum.State;

/// <summary>
/// Snapshot used by the renderer. Built from <see cref="IQubit"/> so any example
/// that updates simulator state automatically drives the 3D scene.
/// </summary>
public sealed class QubitView
{
    public required string Label { get; init; }
    public required IQubit Qubit { get; init; }

    /// <summary>Letter drawn on the gate chip. Null means no chip. Set by the lesson, not guessed from the caption.</summary>
    public string? GateBadge { get; init; }
    public BlochVector Bloch => BlochVector.FromQubit(Qubit);
    public double Probability0 => Qubit.Probability0;
    public double Probability1 => Qubit.Probability1;
    public double Phase0 => Math.Atan2(Qubit.Amplitude0.Imaginary, Qubit.Amplitude0.Real);
    public double Phase1 => Math.Atan2(Qubit.Amplitude1.Imaginary, Qubit.Amplitude1.Real);
}
