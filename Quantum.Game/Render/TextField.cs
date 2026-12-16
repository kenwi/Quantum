namespace Quantum.Render;

/// <summary>
/// A text field sets <see cref="Focused"/> while it owns the keyboard.
/// Enter must not toggle the circuit grid in that case.
/// </summary>
internal static class TextField
{
    public static bool Focused { get; set; }
}
