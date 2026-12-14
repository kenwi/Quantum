using System.Numerics;
using Quantum.State;

namespace Quantum.Render;

/// <summary>
/// Builds pickable targets and educational text from the current scene.
/// Copy explains how each drawn element maps to the simulator representation.
/// </summary>
internal static class HoverCatalog
{
    public static List<HoverTarget> Build(
        SceneState scene,
        float sphereRadius,
        float slotSpacing,
        out string? gateName)
    {
        var targets = new List<HoverTarget>(32);
        gateName = InferGate(scene);

        targets.Add(new HoverTarget(
            HoverKind.Grid,
            "Reference grid",
            "Floor grid for depth. Qubit slots sit above it; it is not part of the quantum state.",
            Vector3.Zero,
            0.35f,
            Priority: 0));

        if (scene.Qubits.Count == 0)
        {
            return targets;
        }

        float originX = -0.5f * (scene.Qubits.Count - 1) * slotSpacing;
        for (int i = 0; i < scene.Qubits.Count; i++)
        {
            QubitView view = scene.Qubits[i];
            Vector3 slot = new(originX + i * slotSpacing, 0f, 0f);
            Vector3 center = slot + new Vector3(0f, 1.25f, 0f);
            float axis = sphereRadius + 0.18f;

            string qubitWho = scene.Qubits.Count > 1
                ? $"Register wire {view.Label}"
                : $"Qubit {view.Label}";

            targets.Add(new HoverTarget(
                HoverKind.QubitSlot,
                qubitWho,
                scene.Qubits.Count > 1
                    ? "One independent product-state wire. This register has no entanglement yet; each sphere is its own qubit."
                    : "A single qubit |psi> = alpha|0> + beta|1>. Everything in this slot is generated from its amplitudes.",
                center,
                sphereRadius + 0.05f,
                Priority: 1));

            targets.Add(new HoverTarget(
                HoverKind.BlochSphere,
                "Bloch sphere",
                "Unit ball of pure qubit states. Poles are computational basis; equator is equal superposition. Drawn from live amplitudes.",
                center,
                sphereRadius,
                Priority: 2));

            targets.Add(new HoverTarget(
                HoverKind.AxisX,
                "Bloch +X axis",
                "Real coherence axis. H|0> points here (+X = |+>). Color matches the red axis line.",
                center + new Vector3(axis, 0f, 0f),
                0.14f,
                Priority: 4));

            targets.Add(new HoverTarget(
                HoverKind.AxisY,
                "Bloch +Y axis",
                "Imaginary coherence axis (world Z here). Relative phase rotates the vector around Z toward +/-Y.",
                center + new Vector3(0f, 0f, axis),
                0.14f,
                Priority: 4));

            targets.Add(new HoverTarget(
                HoverKind.AxisZ,
                "Bloch +Z axis",
                "Computational axis. +Z is |0>, -Z is |1>. z = |alpha|^2 - |beta|^2.",
                center + new Vector3(0f, axis * 0.5f, 0f),
                0.12f,
                Priority: 3));

            targets.Add(new HoverTarget(
                HoverKind.Pole0,
                "|0> pole (+Z)",
                "North pole: definite 0. After measuring 0, the state vector sits here and P(0)=1.",
                center + new Vector3(0f, axis, 0f),
                0.16f,
                Priority: 5));

            targets.Add(new HoverTarget(
                HoverKind.Pole1,
                "|1> pole (-Z)",
                "South pole: definite 1. Pauli-X sends |0> here by swapping amplitudes.",
                center - new Vector3(0f, axis, 0f),
                0.16f,
                Priority: 5));

            Vector3 tip = center + view.Bloch.AsVector3 * sphereRadius;
            targets.Add(new HoverTarget(
                HoverKind.StateVector,
                "State vector",
                $"Bloch tip of the live state. x=2 Re(alpha* beta), y=2 Im(alpha* beta), z=P0-P1. Now ~ ({view.Bloch.X:0.00}, {view.Bloch.Y:0.00}, {view.Bloch.Z:0.00}).",
                tip,
                0.22f,
                Priority: 6));

            Vector3 ampOrigin = slot + new Vector3(1.55f, 0f, 0f);
            const float maxHeight = 2.1f;
            float h0 = Math.Max((float)view.Probability0 * maxHeight, 0.12f);
            float h1 = Math.Max((float)view.Probability1 * maxHeight, 0.12f);

            targets.Add(new HoverTarget(
                HoverKind.BornColumn0,
                "Born column P(0)",
                $"Height is |alpha|^2 = probability of measuring 0. Current P(0)={view.Probability0:0.000}. Phase ring above shows arg(alpha).",
                ampOrigin + new Vector3(-0.22f, h0 * 0.5f, 0f),
                0.28f,
                Priority: 5));

            targets.Add(new HoverTarget(
                HoverKind.BornColumn1,
                "Born column P(1)",
                $"Height is |beta|^2 = probability of measuring 1. Current P(1)={view.Probability1:0.000}. Phase ring above shows arg(beta).",
                ampOrigin + new Vector3(0.22f, h1 * 0.5f, 0f),
                0.28f,
                Priority: 5));

            targets.Add(new HoverTarget(
                HoverKind.PhaseRing0,
                "Phase of alpha",
                "Ring orientation is arg(alpha). Global phase is invisible on the Bloch sphere; relative phase moves the tip around Z.",
                ampOrigin + new Vector3(-0.22f, Math.Max(h0, 0.08f) + 0.18f, 0f),
                0.18f,
                Priority: 5));

            targets.Add(new HoverTarget(
                HoverKind.PhaseRing1,
                "Phase of beta",
                "Ring orientation is arg(beta). A relative minus sign (as in H|1>) flips the vector to -X.",
                ampOrigin + new Vector3(0.22f, Math.Max(h1, 0.08f) + 0.18f, 0f),
                0.18f,
                Priority: 5));

            if (gateName is not null)
            {
                Vector3 chip = center + new Vector3(0f, sphereRadius + 0.55f, 0f);
                targets.Add(new HoverTarget(
                    HoverKind.GateChip,
                    GateTitle(gateName),
                    GateBody(gateName),
                    chip,
                    0.28f,
                    Priority: 7));
            }
        }

        return targets;
    }

    private static string? InferGate(SceneState scene)
    {
        string hay = $"{scene.Title} {scene.Subtitle} {scene.Explanation}";
        if (hay.Contains("Pauli-X", StringComparison.OrdinalIgnoreCase) ||
            hay.Contains(" after X", StringComparison.Ordinal) ||
            hay.Contains("Quantum NOT", StringComparison.OrdinalIgnoreCase))
        {
            return "X";
        }

        if (hay.Contains("Hadamard", StringComparison.OrdinalIgnoreCase) ||
            hay.Contains("H|", StringComparison.Ordinal) ||
            hay.Contains(" H ", StringComparison.Ordinal))
        {
            return "H";
        }

        if (hay.Contains("Measure", StringComparison.OrdinalIgnoreCase) ||
            hay.Contains("Born", StringComparison.OrdinalIgnoreCase))
        {
            return "M";
        }

        return null;
    }

    private static string GateTitle(string gate) => gate switch
    {
        "X" => "Gate: Pauli-X",
        "H" => "Gate: Hadamard",
        "M" => "Operation: Measure",
        _ => $"Gate: {gate}",
    };

    private static string GateBody(string gate) => gate switch
    {
        "X" => "Quantum NOT: swaps alpha and beta. On the Bloch sphere this is a 180-degree rotation about X, flipping |0> <-> |1>.",
        "H" => "Creates (or undoes) equal superposition. H|0>=|+>, H|1>=|->. H is its own inverse: H H = I.",
        "M" => "Computational-basis measurement. Outcome 0/1 with Born probabilities, then the state collapses to that pole.",
        _ => "Unitary or measurement acting on this qubit's amplitudes.",
    };
}
