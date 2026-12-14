using System.Numerics;

namespace Quantum.Render;

/// <summary>Shared slot geometry so the picker and the mesh agree.</summary>
internal static class QubitLayout
{
    public const float SphereRadius = 1.05f;
    public const float SlotSpacing = 3.15f;

    /// <summary>
    /// Born columns sit on +Z (toward a typical camera), clear of the +X cap.
    /// A column on +X hides that cap whenever P(0) is near 1.
    /// </summary>
    public static readonly Vector3 ColumnOffset = new(0f, 0f, 2.15f);
}
