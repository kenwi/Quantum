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

    /// <summary>Columns of the state before this gate, drawn beside the result.</summary>
    public IQubit? Preceding { get; init; }

    /// <summary>Reduced mixed wire: no arrow and no phase rings. Columns use the overrides.</summary>
    public bool Mixed { get; init; }

    /// <summary>Skip the per-wire chance columns. The pair bars already show 00, 01, 10, and 11.</summary>
    public bool HideColumns { get; init; }

    public double? Column0 { get; init; }
    public double? Column1 { get; init; }

    public BlochVector Bloch => Mixed
        ? new BlochVector(0, 0, 0)
        : BlochVector.FromQubit(Qubit);

    public double Probability0 => Column0 ?? Qubit.Probability0;
    public double Probability1 => Column1 ?? Qubit.Probability1;

    public double ProbabilityPlus => Mixed
        ? 0.5
        : (Qubit is Qubit bit ? bit.ProbabilityPlus : PlusOf(Qubit));

    public double Phase0 => Math.Atan2(Qubit.Amplitude0.Imaginary, Qubit.Amplitude0.Real);
    public double Phase1 => Math.Atan2(Qubit.Amplitude1.Imaginary, Qubit.Amplitude1.Real);

    private static double PlusOf(IQubit qubit)
    {
        var overlap = (qubit.Amplitude0 + qubit.Amplitude1) * Math.Sqrt(0.5);
        return overlap.MagnitudeSquared;
    }
}
