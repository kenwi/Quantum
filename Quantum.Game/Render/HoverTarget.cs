using System.Numerics;

namespace Quantum.Render;

public enum HoverKind
{
    BlochSphere,
    AxisX,
    AxisY,
    AxisZ,
    Pole0,
    Pole1,
    StateVector,
    BornColumn0,
    BornColumn1,
    PhaseRing0,
    PhaseRing1,
    QubitSlot,
    GateChip,
    Grid,
    LiveState,
    OnOff,
    Amps,
}

/// <summary>
/// Pickable 3D element with educational copy. Geometry is rebuilt from live scene layout.
/// </summary>
public readonly record struct HoverTarget(
    HoverKind Kind,
    string Title,
    string Body,
    Vector3 Center,
    float Radius,
    int Priority);
