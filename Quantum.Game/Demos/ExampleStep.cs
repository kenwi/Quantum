namespace Quantum.Demos;

/// <summary>
/// One beat of an educational tour. OnEnter sets live Quantum objects; the renderer
/// never hard-codes geometry for a specific demo.
/// </summary>
public sealed class ExampleStep
{
    public required string Title { get; init; }
    public required string Subtitle { get; init; }
    public required string Explanation { get; init; }

    /// <summary>Plain-language copy for the info panel (key I).</summary>
    public required string Eli5 { get; init; }

    /// <summary>Gate boxes under the title, left to right.</summary>
    public IReadOnlyList<string> Recipe { get; init; } = [];

    public Action? OnEnter { get; init; }
    public float HoldSeconds { get; init; } = 12f;
}
