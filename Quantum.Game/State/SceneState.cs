using Quantum.Amplitudes;

namespace Quantum.State;

/// <summary>One dropped gate or sphere, sitting on the flat circuit grid.</summary>
public readonly record struct CircuitMark(
    int Wire,
    int Column,
    bool Sphere,
    string Label,
    string Tip,
    QubitView View,
    double[]? Chances = null,
    bool OnOff = false,
    Complex[]? Amplitudes = null);

/// <summary>
/// Everything the 3D layer needs for one frame. Examples only mutate Quantum state;
/// the visualizer rebuilds geometry from this snapshot.
/// </summary>
public sealed class SceneState
{
    public required string Title { get; init; }
    public required string Subtitle { get; init; }
    public required string Explanation { get; init; }
    public required string Eli5 { get; init; }
    public required IReadOnlyList<QubitView> Qubits { get; init; }

    /// <summary>Wire count while the circuit is open. Zero on the lesson tour.</summary>
    public int CircuitWireCount { get; init; }

    /// <summary>Column count while the circuit is open. Zero on the lesson tour.</summary>
    public int CircuitColumnCount { get; init; }

    /// <summary>Gates and spheres the user has dropped. Empty cells are absent.</summary>
    public IReadOnlyList<CircuitMark> CircuitMarks { get; init; } = [];

    public string? OutcomeNote { get; init; }
    public int ExampleIndex { get; init; }
    public int ExampleCount { get; init; }
    public bool Paused { get; init; }
    public bool Edited { get; init; }
    public bool ShowEli5 { get; init; }
    public bool ShowHelp { get; init; }
    public bool ShowHud { get; init; } = true;
    public int ActiveQubit { get; init; }
    public double Theta { get; init; }
    public double Phi { get; init; }

    /// <summary>False at the Bloch poles, where arg(alpha* beta) is undefined.</summary>
    public bool PhiDefined { get; init; }
    public float HoldProgress { get; init; }

    /// <summary>P(00), P(01), P(10), P(11) when a two-qubit vector is on screen.</summary>
    public double[]? Joint { get; init; }

    /// <summary>First wire index the joint bars belong to.</summary>
    public int JointWire { get; init; }

    /// <summary>How many draws landed on 00, 01, 10, and 11.</summary>
    public int[]? PairCounts { get; init; }

    /// <summary>Gates that prepared the picture, left to right.</summary>
    public IReadOnlyList<string> Recipe { get; init; } = [];

    public bool ShowShots { get; init; }
    public int ShotWire { get; init; }
    public int Shot0 { get; init; }
    public int Shot1 { get; init; }

    public bool MotionActive { get; init; }
    public int MotionIndex { get; init; }
    public float MotionT { get; init; }
    public BlochVector MotionFrom { get; init; }
    public BlochVector MotionTo { get; init; }
}
