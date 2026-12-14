using Quantum.Gates;
using Quantum.Qubits;

namespace Quantum.Register;

/// <summary>
/// Independent (product-state) qubits only - no entanglement.
/// Each wire is stored separately; a state-vector model would be needed for Bell pairs etc.
/// </summary>
public sealed class QubitRegister
{
    private readonly List<Qubit> _qubits = [];
    private static readonly Random SharedRandom = new();

    public int QubitCount => _qubits.Count;

    /// <summary>
    /// Basis size of a full state vector for this width: 2^n.
    /// Refuses widths that do not fit in a signed 32-bit count (n &gt; 30), instead of wrapping the shift.
    /// </summary>
    public int BasisStateCount => QubitCount switch
    {
        < 0 or > 30 => throw new InvalidOperationException(
            $"A {QubitCount}-qubit state vector (2^{QubitCount} amplitudes) does not fit in a 32-bit count."),
        _ => 1 << QubitCount,
    };

    public IQubit this[int index] => _qubits[index];

    public void Add(Qubit qubit) => _qubits.Add(qubit.Clone());

    public void Set(int index, Qubit qubit)
    {
        EnsureIndex(index);
        _qubits[index] = qubit.Clone();
    }

    public void Apply(int index, IGate gate)
    {
        EnsureIndex(index);
        _qubits[index] = gate.Apply(_qubits[index]);
    }

    public void ApplyAll(IGate gate)
    {
        for (var i = 0; i < _qubits.Count; i++)
        {
            _qubits[i] = gate.Apply(_qubits[i]);
        }
    }

    /// <summary>
    /// Measure one qubit and collapse it. Other wires stay unchanged (product state).
    /// </summary>
    public int Measure(int index, Random? random = null)
    {
        EnsureIndex(index);
        return _qubits[index].Measure(random ?? SharedRandom);
    }

    /// <summary>
    /// Measure every qubit. Index 0 is the first qubit added.
    /// </summary>
    public int[] MeasureAll(Random? random = null)
    {
        random ??= SharedRandom;
        return [.. _qubits.Select(q => q.Measure(random))];
    }

    public void Print()
    {
        Console.WriteLine($"Register ({QubitCount} qubit(s)):");
        for (var i = 0; i < _qubits.Count; i++)
        {
            var q = _qubits[i];
            Console.WriteLine(
                $"  q[{i}] = {q}  P(0)={q.Probability0:0.###}  P(1)={q.Probability1:0.###}");
        }
    }

    private void EnsureIndex(int index)
    {
        if (index is < 0 || index >= _qubits.Count)
        {
            throw new ArgumentOutOfRangeException(
                nameof(index),
                index,
                $"Valid indices are 0..{_qubits.Count - 1}.");
        }
    }
}
