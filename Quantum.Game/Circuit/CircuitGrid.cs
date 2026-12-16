using Quantum.Demos;
using Quantum.Gates;
using Quantum.Qubits;
using Quantum.Register;
using Quantum.State;

namespace Quantum.Circuit;

/// <summary>
/// Two wires and a handful of columns. Empty means do nothing.
/// A click cycles empty, H, X. Two clicks in one column place CNOT, control then target.
/// </summary>
public sealed class CircuitGrid
{
    public const int Wires = 2;
    public const int Columns = 6;

    public enum Op
    {
        Empty,
        H,
        X,
        Control,
        Target,
    }

    private readonly Op[,] _cells = new Op[Wires, Columns];
    private int _armWire = -1;
    private int _armColumn = -1;

    public bool Open { get; private set; }

    public Op Cell(int wire, int column) => _cells[wire, column];

    public void Enter(ExampleTour tour)
    {
        Open = true;
        tour.Pause();
    }

    public void Leave() => Open = false;

    public void Clear()
    {
        Array.Clear(_cells);
        _armWire = -1;
        _armColumn = -1;
    }

    /// <summary>H on the top wire, then CNOT down onto the second wire.</summary>
    public void LoadBell(ExampleTour tour)
    {
        Clear();
        _cells[0, 0] = Op.H;
        _cells[0, 1] = Op.Control;
        _cells[1, 1] = Op.Target;
        Enter(tour);
    }

    public void Click(int wire, int column)
    {
        if (wire is < 0 or >= Wires || column is < 0 or >= Columns)
        {
            return;
        }

        if (ColumnIsCnot(column))
        {
            ClearColumn(column);
            Disarm();
            return;
        }

        if (_armColumn == column && _armWire >= 0 && _armWire != wire)
        {
            ClearColumn(column);
            _cells[_armWire, column] = Op.Control;
            _cells[wire, column] = Op.Target;
            Disarm();
            return;
        }

        _cells[wire, column] = _cells[wire, column] switch
        {
            Op.Empty => Op.H,
            Op.H => Op.X,
            _ => Op.Empty,
        };
        _armWire = wire;
        _armColumn = column;
    }

    public StateVector Run()
    {
        StateVector state = StateVector.FromProduct(Qubit.Zero, Qubit.Zero);
        for (int column = 0; column < Columns; column++)
        {
            if (TryCnot(column, out int control, out int target))
            {
                Cnot.Apply(state, control, target);
                continue;
            }

            ApplySingle(state, 0, column);
            ApplySingle(state, 1, column);
        }

        return state;
    }

    public SceneState BuildScene(SceneState tour)
    {
        StateVector state = Run();
        bool mixed = !state.TryProduct(out Qubit q0, out Qubit q1);
        var qubits = new List<QubitView>(Wires);
        for (int wire = 0; wire < Wires; wire++)
        {
            double? column0 = null;
            double? column1 = null;
            if (mixed)
            {
                (double p0, double p1, _, _, _) = state.Reduced(wire);
                column0 = p0;
                column1 = p1;
            }

            qubits.Add(new QubitView
            {
                Label = wire == 0 ? "q0" : "q1",
                Qubit = wire == 0 ? q0 : q1,
                GateBadge = Badge(wire),
                Mixed = mixed,
                Column0 = column0,
                Column1 = column1,
            });
        }

        double theta = 0;
        double phi = 0;
        bool phiDefined = false;
        if (!mixed)
        {
            q0.GetBlochAngles(out theta, out phi, out phiDefined);
        }

        return new SceneState
        {
            Title = "Circuit",
            Subtitle = "Two wires, left to right",
            Explanation = "Starts from sure 0. Empty cells do nothing. H then CNOT is a Bell pair.",
            Eli5 =
                "Each row is a wire. Time moves left to right. Click a cell to cycle empty, H, and X. Click a cell, then the other wire in that same column, to place CNOT: the first click is the control, the second is the target. Click a CNOT column again to clear it. Clear empties the whole grid. The spheres and bars are the state after the last column.",
            Qubits = qubits,
            ExampleCount = 0,
            Paused = true,
            ShowHud = tour.ShowHud,
            ShowHelp = tour.ShowHelp,
            ShowEli5 = tour.ShowEli5,
            Theta = theta,
            Phi = phi,
            PhiDefined = phiDefined,
            Joint = [state.Probability(0), state.Probability(1), state.Probability(2), state.Probability(3)],
            Recipe = Recipe(),
        };
    }

    private void ApplySingle(StateVector state, int wire, int column)
    {
        IGate? gate = _cells[wire, column] switch
        {
            Op.H => Hadamard.Instance,
            Op.X => PauliX.Instance,
            _ => null,
        };
        if (gate is not null)
        {
            state.Apply(wire, gate);
        }
    }

    private bool ColumnIsCnot(int column) => TryCnot(column, out _, out _);

    private bool TryCnot(int column, out int control, out int target)
    {
        control = -1;
        target = -1;
        for (int wire = 0; wire < Wires; wire++)
        {
            if (_cells[wire, column] == Op.Control)
            {
                control = wire;
            }
            else if (_cells[wire, column] == Op.Target)
            {
                target = wire;
            }
        }

        return control >= 0 && target >= 0 && control != target;
    }

    private void ClearColumn(int column)
    {
        for (int wire = 0; wire < Wires; wire++)
        {
            _cells[wire, column] = Op.Empty;
        }
    }

    private void Disarm()
    {
        _armWire = -1;
        _armColumn = -1;
    }

    private string? Badge(int wire)
    {
        for (int column = Columns - 1; column >= 0; column--)
        {
            if (TryCnot(column, out int control, out int target) && (wire == control || wire == target))
            {
                return "CX";
            }

            if (_cells[wire, column] == Op.H)
            {
                return "H";
            }

            if (_cells[wire, column] == Op.X)
            {
                return "X";
            }
        }

        return null;
    }

    private List<string> Recipe()
    {
        var recipe = new List<string>();
        for (int column = 0; column < Columns; column++)
        {
            if (TryCnot(column, out _, out _))
            {
                recipe.Add("CX");
                continue;
            }

            if (_cells[0, column] is Op.H)
            {
                recipe.Add("H");
            }
            else if (_cells[0, column] is Op.X)
            {
                recipe.Add("X");
            }

            if (_cells[1, column] is Op.H)
            {
                recipe.Add("H");
            }
            else if (_cells[1, column] is Op.X)
            {
                recipe.Add("X");
            }
        }

        return recipe;
    }
}
