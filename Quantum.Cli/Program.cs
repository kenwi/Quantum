using Quantum.Gates;
using Quantum.Qubits;
using Quantum.Register;

namespace Quantum.HelloWorld;

/// <summary>
/// Hello-world for the educational qubit simulator.
///
/// A qubit is |psi> = alpha|0> + beta|1> where alpha and beta are complex amplitudes.
/// Measuring yields 0 with probability |alpha|² and 1 with probability |beta|²,
/// then the state collapses to that outcome.
///
/// Gates are unitary maps on those amplitudes:
///   - PauliX (quantum NOT): flips |0> <-> |1>
///   - Hadamard: puts |0> into equal superposition (and can undo it)
///
/// Layout: Quantum.Game vertical slices + Quantum.Cli host.
/// </summary>
internal static class Program
{
    private static void Main()
    {
        Console.WriteLine("Quantum hello-world");
        Console.WriteLine("===================");
        Console.WriteLine();

        DemoClassicalBitFlip();
        Console.WriteLine();

        DemoSuperpositionAndMeasurement();
        Console.WriteLine();

        DemoHadamardIsItsOwnInverse();
        Console.WriteLine();

        DemoRegister();
    }

    private static void DemoClassicalBitFlip()
    {
        Console.WriteLine("1) Pauli-X (quantum NOT) on |0>");
        var bit = Qubit.Zero;
        Print("start", bit);

        bit = bit.Apply(PauliX.Instance);
        Print("after X", bit);
        Console.WriteLine("   Expected: |1>  (X flips computational basis states)");
    }

    private static void DemoSuperpositionAndMeasurement()
    {
        Console.WriteLine("2) Hadamard creates superposition; measurement collapses it");
        var bit = Qubit.Zero.Apply(Hadamard.Instance);
        Print("H|0>", bit);
        Console.WriteLine($"   Born rule: P(0)={bit.Probability0:0.###}, P(1)={bit.Probability1:0.###}");

        // Fixed seed so a first teaching run is reproducible.
        var outcome = bit.Measure(new Random(42));
        Print($"after measure -> {outcome}", bit);
        Console.WriteLine("   After measurement the amplitudes are (1,0) or (0,1).");
    }

    private static void DemoHadamardIsItsOwnInverse()
    {
        Console.WriteLine("3) Applying Hadamard twice returns the original state");
        var start = Qubit.One;
        var once = start.Apply(Hadamard.Instance);
        var twice = once.Apply(Hadamard.Instance);
        Print("start |1>", start);
        Print("H|1>", once);
        Print("H H|1>", twice);
        Console.WriteLine("   H is Hermitian and unitary: H+ = H = H^{-1}.");
    }

    private static void DemoRegister()
    {
        Console.WriteLine("4) A two-qubit product-state register");
        var register = new QubitRegister();
        register.Add(Qubit.Zero);
        register.Add(Qubit.Zero);
        register.Apply(0, Hadamard.Instance);
        register.Apply(1, PauliX.Instance);
        register.Print();

        var results = register.MeasureAll(new Random(7));
        Console.WriteLine($"   Measured bits: [{string.Join(", ", results)}]");
        Console.WriteLine("   Note: this register stores product states only (no entanglement yet).");
    }

    private static void Print(string label, IQubit bit) =>
        Console.WriteLine($"   {label,-18} {bit}");
}
