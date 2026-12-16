using Quantum.Register;

namespace Quantum.Gates;

/// <summary>
/// Controlled-NOT on a two-qubit state vector. Not a single-qubit <see cref="IGate"/>.
/// </summary>
public static class Cnot
{
    /// <summary>
    /// Flip the target bit where the control bit is 1.
    /// Index layout is |q0 q1>: index = q0 * 2 + q1.
    /// </summary>
    public static void Apply(StateVector state, int control, int target)
    {
        if (control == target)
        {
            throw new ArgumentException("CNOT control and target must be different wires.");
        }

        if (state.QubitCount != 2 || control is < 0 or > 1 || target is < 0 or > 1)
        {
            throw new ArgumentException("This tour CNOT is the two-qubit gate.");
        }

        // |10> <-> |11> when q0 controls q1. |01> <-> |11> when q1 controls q0.
        if (control == 0)
        {
            state.Swap(2, 3);
        }
        else
        {
            state.Swap(1, 3);
        }
    }
}
