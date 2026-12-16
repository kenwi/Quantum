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

    /// <summary>The bottom grid. Enter toggles this while the circuit is open.</summary>
    public bool GridShown { get; private set; } = true;

    public readonly record struct WireReadout(float X, float Y, float Z, double P0, double P1)
    {
        public float Length => MathF.Sqrt(X * X + Y * Y + Z * Z);
    }

    public readonly record struct ColumnReadout(
        WireReadout Top,
        WireReadout Bottom,
        double P00,
        double P01,
        double P10,
        double P11);

    public enum Drop
    {
        H,
        X,
        Cnot,
    }

    public Op Cell(int wire, int column) => _cells[wire, column];

    public void Enter(ExampleTour tour)
    {
        Open = true;
        GridShown = true;
        tour.Pause();
    }

    public void Leave() => Open = false;

    public void ToggleGrid() => GridShown = !GridShown;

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

    /// <summary>Drop a palette gate onto a wire. CNOT uses that wire as control and the other as target.</summary>
    public void DropOn(int wire, int column, Drop drop)
    {
        if (wire is < 0 or >= Wires || column is < 0 or >= Columns)
        {
            return;
        }

        Disarm();
        if (drop == Drop.Cnot)
        {
            int other = wire == 0 ? 1 : 0;
            ClearColumn(column);
            _cells[wire, column] = Op.Control;
            _cells[other, column] = Op.Target;
            return;
        }

        if (ColumnIsCnot(column))
        {
            ClearColumn(column);
        }

        _cells[wire, column] = drop == Drop.H ? Op.H : Op.X;
    }

    public StateVector Run()
    {
        StateVector state = Fresh();
        for (int column = 0; column < Columns; column++)
        {
            ApplyColumn(state, column);
        }

        return state;
    }

    /// <summary>State after each column, left to right, starting from sure 0.</summary>
    public ColumnReadout[] Readouts()
    {
        var readouts = new ColumnReadout[Columns];
        StateVector state = Fresh();
        for (int column = 0; column < Columns; column++)
        {
            ApplyColumn(state, column);
            (double p0, double p1, double x, double y, double z) = state.Reduced(0);
            (double q0, double q1, double x1, double y1, double z1) = state.Reduced(1);
            readouts[column] = new ColumnReadout(
                new WireReadout((float)x, (float)y, (float)z, p0, p1),
                new WireReadout((float)x1, (float)y1, (float)z1, q0, q1),
                state.Probability(0),
                state.Probability(1),
                state.Probability(2),
                state.Probability(3));
        }

        return readouts;
    }

    private List<QubitView[]> ColumnViews()
    {
        var columns = new List<QubitView[]>(Columns);
        StateVector state = Fresh();
        for (int column = 0; column < Columns; column++)
        {
            ApplyColumn(state, column);
            bool mixed = !state.TryProduct(out Qubit q0, out Qubit q1);
            var pair = new QubitView[Wires];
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

                pair[wire] = new QubitView
                {
                    Label = wire == 0 ? "q0" : "q1",
                    Qubit = wire == 0 ? q0 : q1,
                    GateBadge = ColumnBadge(wire, column),
                    Mixed = mixed,
                    HideColumns = true,
                    Column0 = column0,
                    Column1 = column1,
                };
            }

            columns.Add(pair);
        }

        return columns;
    }

    private string? ColumnBadge(int wire, int column)
    {
        if (TryCnot(column, out int control, out _) && wire == control)
        {
            return "CX";
        }

        return _cells[wire, column] switch
        {
            Op.H => "H",
            Op.X => "X",
            _ => null,
        };
    }

    private static StateVector Fresh() => StateVector.FromProduct(Qubit.Zero, Qubit.Zero);

    private void ApplyColumn(StateVector state, int column)
    {
        if (TryCnot(column, out int control, out int target))
        {
            Cnot.Apply(state, control, target);
            return;
        }

        ApplySingle(state, 0, column);
        ApplySingle(state, 1, column);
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
                HideColumns = mixed,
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
            Explanation = GridShown
                ? "Each column is a pair of spheres, left to right. Enter hides the circuit grid."
                : "Each column is a pair of spheres, left to right. Enter shows the circuit grid.",
            CircuitColumns = ColumnViews(),
            Eli5 =
                "The grid stays on screen. Each row is a wire and time moves left to right. Beside every column is the state after that column: a small Bloch disk for each wire, and four bars for the pair chances 00, 01, 10, and 11. Drag H, X, or CX from the palette onto a cell. A click still cycles empty, H, and X. Two clicks in one column still place CNOT, control then target. Clear empties the grid.",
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
