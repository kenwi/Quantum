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
        float slotSpacing)
    {
        var targets = new List<HoverTarget>(32);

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

            string slotBody = scene.Qubits.Count == 1
                ? "A single qubit |psi> = alpha|0> + beta|1>. Everything in this slot is generated from its amplitudes."
                : view.Mixed
                    ? "This wire belongs to an entangled pair. It has no arrow of its own. The four bars are the state, and measuring one wire sets the other."
                    : "One independent product-state wire. This register has no entanglement yet; each sphere is its own qubit.";
            targets.Add(new HoverTarget(
                HoverKind.QubitSlot,
                qubitWho,
                slotBody,
                center,
                sphereRadius + 0.05f,
                Priority: 1));

            targets.Add(new HoverTarget(
                HoverKind.BlochSphere,
                "Bloch sphere",
                "The surface of the ball. Sure states sit on it: up is sure 0, down is sure 1, the equator is fifty-fifty. Mixed states would sit inside, and this view does not draw them.",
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
                "The green axis, toward you or away from you. The phi slider walks the arrow from the red axis toward this one. Up and down stay the blue axis.",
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
                $"Tip of the live arrow. x and y use alpha-conjugate times beta (flip alpha's imaginary sign, then multiply by beta). z is P(0) minus P(1): up when 0 is likelier. Now about ({view.Bloch.X:0.00}, {view.Bloch.Y:0.00}, {view.Bloch.Z:0.00}).",
                tip,
                0.22f,
                Priority: 6));

            Vector3 ampOrigin = slot + QubitLayout.ColumnOffset;
            const float maxHeight = 2.1f;
            float h0 = Math.Max((float)view.Probability0 * maxHeight, 0.12f);
            float h1 = Math.Max((float)view.Probability1 * maxHeight, 0.12f);

            string phase0 = view.Probability0 > 1e-4
                ? "Phase ring above shows arg(alpha)."
                : "No phase ring: alpha is zero, so arg(alpha) is undefined.";
            targets.Add(new HoverTarget(
                HoverKind.BornColumn0,
                "Born column P(0)",
                $"Height is |alpha|^2 = probability of measuring 0. Current P(0)={view.Probability0:0.000}. {phase0}",
                ampOrigin + new Vector3(-0.22f, h0 * 0.5f, 0f),
                0.28f,
                Priority: 5));

            string phase1 = view.Probability1 > 1e-4
                ? "Phase ring above shows arg(beta)."
                : "No phase ring: beta is zero, so arg(beta) is undefined.";
            targets.Add(new HoverTarget(
                HoverKind.BornColumn1,
                "Born column P(1)",
                $"Height is |beta|^2 = probability of measuring 1. Current P(1)={view.Probability1:0.000}. {phase1}",
                ampOrigin + new Vector3(0.22f, h1 * 0.5f, 0f),
                0.28f,
                Priority: 5));

            if (view.Probability0 > 1e-4)
            {
            targets.Add(new HoverTarget(
                HoverKind.PhaseRing0,
                "Phase of alpha",
                "The dot on the ring is the angle of this amplitude. If the column below is missing, ignore the ring: a zero amplitude has no angle. Twisting both amplitudes by the same amount does not move the arrow. Only the difference between them does.",
                ampOrigin + new Vector3(-0.22f, Math.Max(h0, 0.08f) + 0.18f, 0f),
                0.18f,
                Priority: 5));
            }

            if (view.Probability1 > 1e-4)
            {
            targets.Add(new HoverTarget(
                HoverKind.PhaseRing1,
                "Phase of beta",
                "The dot on the ring is the angle of this amplitude. If the column below is missing, ignore the ring: a zero amplitude has no angle. Twisting both amplitudes by the same amount does not move the arrow. Only the difference between them does.",
                ampOrigin + new Vector3(0.22f, Math.Max(h1, 0.08f) + 0.18f, 0f),
                0.18f,
                Priority: 5));
            }

            if (!string.IsNullOrEmpty(view.GateBadge))
            {
                Vector3 chip = center + new Vector3(0f, sphereRadius + 0.55f, 0f);
                targets.Add(new HoverTarget(
                    HoverKind.GateChip,
                    GateTitle(view.GateBadge),
                    GateBody(view.GateBadge),
                    chip,
                    0.28f,
                    Priority: 7));
            }
        }

        return targets;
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
        "X" => "Swaps the two amplitudes. Sure 0 and sure 1 trade places, top and bottom. The turn is around the red axis, so the fifty-fifty arrow that lies on that axis stays where it is.",
        "H" => "Creates (or undoes) equal superposition. H|0>=|+>, H|1>=|->. H is its own inverse: H H = I.",
        "M" => "Computational-basis measurement. Outcome 0/1 with Born probabilities, then the state collapses to that pole.",
        _ => "Unitary or measurement acting on this qubit's amplitudes.",
    };
}
