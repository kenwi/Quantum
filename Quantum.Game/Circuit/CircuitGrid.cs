using Quantum.Amplitudes;
using Quantum.Demos;
using Quantum.Qubits;
using Quantum.State;

namespace Quantum.Circuit;

/// <summary>
/// Rows are wires and columns run left to right. A cell stays empty until a gate or a sphere is dropped on it.
/// </summary>
public sealed class CircuitGrid
{
    public const int MaxWires = 4;
    public const int MaxColumns = 8;

    public enum Op
    {
        Empty,
        H,
        X,
        Control,
        Target,
        Sphere,
        Live,
        OnOff,
        Amps,
    }

    public enum Drop
    {
        H,
        X,
        Cnot,
        Sphere,
        Live,
        OnOff,
        Amps,
    }

    public enum Start
    {
        Zero,
        One,
        Plus,
        Minus,
    }

    private Op[,] _cells = new Op[2, 4];
    private Start[] _initial = [Start.Zero, Start.Zero];

    public int WireCount { get; private set; } = 2;

    public int ColumnCount { get; private set; } = 4;

    public bool Open { get; private set; }

    /// <summary>The bottom grid. Enter toggles this while the circuit is open.</summary>
    public bool GridShown { get; private set; } = true;

    /// <summary>T hides the top bar and the footer so the toolbox sits on the bottom edge.</summary>
    public bool ChromeHidden { get; private set; }

    public Op Cell(int wire, int column) => _cells[wire, column];

    public Start Initial(int wire) => _initial[wire];

    public void Enter(ExampleTour tour)
    {
        Open = true;
        GridShown = true;
        tour.Pause();
    }

    public void Leave() => Open = false;

    public void ToggleGrid() => GridShown = !GridShown;

    public void ToggleChrome() => ChromeHidden = !ChromeHidden;

    public void CycleInitial(int wire)
    {
        if (wire < 0 || wire >= WireCount)
        {
            return;
        }

        _initial[wire] = _initial[wire] switch
        {
            Start.Zero => Start.One,
            Start.One => Start.Plus,
            Start.Plus => Start.Minus,
            _ => Start.Zero,
        };
    }

    public void AddWire()
    {
        if (WireCount >= MaxWires)
        {
            return;
        }

        var next = new Op[WireCount + 1, ColumnCount];
        CopyInto(next);
        _cells = next;
        var starts = new Start[WireCount + 1];
        Array.Copy(_initial, starts, WireCount);
        _initial = starts;
        WireCount++;
    }

    public void RemoveWire()
    {
        if (WireCount <= 1)
        {
            return;
        }

        int drop = WireCount - 1;
        for (int column = 0; column < ColumnCount; column++)
        {
            if (_cells[drop, column] is Op.Control or Op.Target)
            {
                ClearCnot(column);
            }
        }

        var next = new Op[WireCount - 1, ColumnCount];
        CopyInto(next);
        _cells = next;
        var starts = new Start[WireCount - 1];
        Array.Copy(_initial, starts, WireCount - 1);
        _initial = starts;
        WireCount--;
    }

    public void AddColumn()
    {
        if (ColumnCount >= MaxColumns)
        {
            return;
        }

        var next = new Op[WireCount, ColumnCount + 1];
        CopyInto(next);
        _cells = next;
        ColumnCount++;
    }

    public void RemoveColumn()
    {
        if (ColumnCount <= 1)
        {
            return;
        }

        var next = new Op[WireCount, ColumnCount - 1];
        CopyInto(next);
        _cells = next;
        ColumnCount--;
    }

    public void Clear()
    {
        _cells = new Op[WireCount, ColumnCount];
    }

    public void ClearCell(int wire, int column)
    {
        if (!Inside(wire, column))
        {
            return;
        }

        if (_cells[wire, column] is Op.Control or Op.Target)
        {
            ClearCnot(column);
            return;
        }

        _cells[wire, column] = Op.Empty;
    }

    /// <summary>One gate and one sphere, so a capture can show both.</summary>
    public void PlaceSample()
    {
        Clear();
        DropOn(0, 0, Drop.H);
        DropOn(0, 1, Drop.Sphere);
    }

    /// <summary>Hadamard, then a live-state readout in the next cell.</summary>
    public void PlaceLive()
    {
        Clear();
        DropOn(0, 0, Drop.H);
        DropOn(0, 1, Drop.Live);
    }

    /// <summary>Hadamard, then an On/Off readout and an amplitude matrix.</summary>
    public void PlaceMeasure()
    {
        Clear();
        DropOn(0, 0, Drop.H);
        DropOn(0, 1, Drop.OnOff);
        DropOn(0, 2, Drop.Amps);
    }

    /// <summary>Three wires, so an amplitude matrix fills 2 columns and 3 rows.</summary>
    public void PlaceAmpSpan()
    {
        AddWire();
        Clear();
        DropOn(0, 0, Drop.H);
        DropOn(0, 1, Drop.Amps);
    }

    public void DropOn(int wire, int column, Drop drop)
    {
        if (!Inside(wire, column))
        {
            return;
        }

        ClearCnot(column);
        if (drop == Drop.Cnot)
        {
            if (WireCount < 2)
            {
                return;
            }

            int other = (wire + 1) % WireCount;
            _cells[wire, column] = Op.Control;
            _cells[other, column] = Op.Target;
            return;
        }

        _cells[wire, column] = drop switch
        {
            Drop.H => Op.H,
            Drop.X => Op.X,
            Drop.Sphere => Op.Sphere,
            Drop.Live => Op.Live,
            Drop.OnOff => Op.OnOff,
            Drop.Amps => Op.Amps,
            _ => Op.Empty,
        };
    }

    /// <summary>Basis probabilities at a live-state cell, or null when the cell is something else.</summary>
    public double[]? Chances(int wire, int column)
    {
        if (!Inside(wire, column) || _cells[wire, column] != Op.Live)
        {
            return null;
        }

        return BasisOf(Evolve(column));
    }

    public string ChanceTip(int wire, int column)
    {
        double[]? chances = Chances(wire, column);
        return chances is null ? "" : FormatChances(chances);
    }

    /// <summary>Chance this wire is on, or null when the cell is not an On/Off block.</summary>
    public double? OnChance(int wire, int column)
    {
        if (!Inside(wire, column) || _cells[wire, column] != Op.OnOff)
        {
            return null;
        }

        return ViewOf(Evolve(column), wire, $"q{wire}").Probability1;
    }

    /// <summary>Phase-locked amplitudes at an amplitude-matrix cell, or null otherwise.</summary>
    public Complex[]? AmplitudesAt(int wire, int column)
    {
        if (!Inside(wire, column) || _cells[wire, column] != Op.Amps)
        {
            return null;
        }

        return PhaseLocked(Evolve(column));
    }

    /// <summary>Quirk's On/Off word: On, Off, or a one-decimal percent.</summary>
    public static string OnOffWord(double probability)
    {
        double percent = probability * 100.0;
        if (percent > 99.95)
        {
            return "On";
        }

        if (percent < 0.05)
        {
            return "Off";
        }

        return percent.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "%";
    }

    public static string OnOffTip(double probability) =>
        $"{OnOffWord(probability)}. Chance this wire is on if measured. Later columns stay as they are.";

    /// <summary>
    /// Circuit cells an amplitude matrix fills, starting at the drop.
    /// Three wires use 2 columns and 3 rows.
    /// </summary>
    public static (int Columns, int Rows) AmpSpan(int wires)
    {
        if (wires <= 1)
        {
            return (2, 1);
        }

        int columns = wires % 2 == 0 ? wires : (wires + 1) / 2;
        return (columns, wires);
    }

    public static (int Columns, int Rows) MatrixShape(int count)
    {
        if (count <= 2)
        {
            return (Math.Max(1, count), 1);
        }

        int bits = 0;
        int n = count;
        while (n > 1)
        {
            n >>= 1;
            bits++;
        }

        int columns = 1 << (bits / 2);
        return (columns, count / columns);
    }

    /// <summary>
    /// Matrix cell to state index. Columns vary the top wires, rows the lower wires.
    /// </summary>
    public static int MatrixIndex(int row, int column, int columns, int wires)
    {
        int quirk = row * columns + column;
        int index = 0;
        for (int wire = 0; wire < wires; wire++)
        {
            if ((quirk & (1 << wire)) != 0)
            {
                index |= 1 << (wires - 1 - wire);
            }
        }

        return index;
    }

    public static string AxisLabel(int value, int bits)
    {
        string name = Convert.ToString(value, 2).PadLeft(Math.Max(1, bits), '0');
        return name + "_";
    }

    public SceneState BuildScene(SceneState tour)
    {
        var marks = new List<CircuitMark>();
        var qubits = new List<QubitView>(WireCount);
        Complex[] final = Evolve(ColumnCount - 1);
        for (int wire = 0; wire < WireCount; wire++)
        {
            qubits.Add(ViewOf(final, wire, $"q{wire}"));
        }

        for (int column = 0; column < ColumnCount; column++)
        {
            Complex[] state = Evolve(column);
            for (int wire = 0; wire < WireCount; wire++)
            {
                Op op = _cells[wire, column];
                if (op == Op.Empty)
                {
                    continue;
                }

                bool sphere = op == Op.Sphere;
                bool live = op == Op.Live;
                bool onOff = op == Op.OnOff;
                bool amps = op == Op.Amps;
                double[]? chances = live ? BasisOf(state) : null;
                Complex[]? amplitudes = amps ? PhaseLocked(state) : null;
                string label = LabelOf(wire, column);
                QubitView view = ViewOf(state, wire, $"q{wire}");
                string tip = sphere
                    ? StateOf(state, wire)
                    : chances is not null
                        ? FormatChances(chances)
                        : onOff
                            ? OnOffTip(view.Probability1)
                            : amplitudes is not null
                                ? FormatAmplitudes(amplitudes)
                                : TipOf(op, wire);
                marks.Add(new CircuitMark(
                    wire,
                    column,
                    sphere,
                    label,
                    tip,
                    view,
                    chances,
                    onOff,
                    amplitudes));
            }
        }

        return new SceneState
        {
            Title = "Circuit",
            Subtitle = "Rows and columns",
            Explanation = GridShown
                ? "Drop a gate or a sphere on a cell. Enter hides the circuit grid."
                : "Drop a gate or a sphere on a cell. Enter shows the circuit grid.",
            CircuitWireCount = WireCount,
            CircuitColumnCount = ColumnCount,
            CircuitMarks = marks,
            Eli5 =
                "The grid starts empty. Drag H, X, CX, a sphere, Live, On/Off, or Amps onto a cell. A gate shows up in that cell and as a block in the 3D grid. A sphere shows the state of that wire after the gates to its left. Live draws the probabilities of the state so far. On/Off shows whether that wire would be on. Amps draws the amplitude matrix. Neither one collapses later columns. Each row has a starting state. +row and +col grow the grid. -row and -col shrink it, and the last row and the last column stay.",
            Qubits = qubits,
            ExampleCount = 0,
            Paused = true,
            ShowHud = tour.ShowHud,
            ShowHelp = tour.ShowHelp,
            ShowEli5 = tour.ShowEli5,
            Recipe = Recipe(),
        };
    }

    public static string StartLabel(Start start) => start switch
    {
        Start.One => "|1>",
        Start.Plus => "|+>",
        Start.Minus => "|->",
        _ => "|0>",
    };

    private QubitView ViewOf(Complex[] state, int wire, string label)
    {
        (double x, double y, double z) = BlochOf(state, wire);
        double length = Math.Sqrt(x * x + y * y + z * z);
        bool mixed = length < 0.97;
        Qubit qubit = mixed
            ? Qubit.Zero
            : Qubit.FromBloch(Math.Acos(Math.Clamp(z, -1, 1)), Math.Atan2(y, x));
        double p0 = (1 + z) * 0.5;
        return new QubitView
        {
            Label = label,
            Qubit = qubit,
            Mixed = mixed,
            HideColumns = true,
            Column0 = p0,
            Column1 = 1 - p0,
        };
    }

    private Complex[] Evolve(int throughColumn)
    {
        Complex[] amp = Product();
        int last = Math.Min(throughColumn, ColumnCount - 1);
        for (int column = 0; column <= last; column++)
        {
            ApplyColumn(amp, column);
        }

        return amp;
    }

    private Complex[] Product()
    {
        Complex[] amp = [Complex.One];
        for (int wire = 0; wire < WireCount; wire++)
        {
            Qubit q = QubitOf(_initial[wire]);
            var next = new Complex[amp.Length * 2];
            for (int i = 0; i < amp.Length; i++)
            {
                next[(i << 1) | 0] = amp[i] * q.Amplitude0;
                next[(i << 1) | 1] = amp[i] * q.Amplitude1;
            }

            amp = next;
        }

        return amp;
    }

    private void ApplyColumn(Complex[] amp, int column)
    {
        if (TryCnot(column, out int control, out int target))
        {
            ApplyCnot(amp, control, target);
            return;
        }

        for (int wire = 0; wire < WireCount; wire++)
        {
            if (_cells[wire, column] == Op.H)
            {
                ApplySingle(amp, wire, hadamard: true);
            }
            else if (_cells[wire, column] == Op.X)
            {
                ApplySingle(amp, wire, hadamard: false);
            }
        }
    }

    private void ApplySingle(Complex[] amp, int wire, bool hadamard)
    {
        int bit = Bit(wire);
        double s = Math.Sqrt(0.5);
        for (int i = 0; i < amp.Length; i++)
        {
            if ((i & bit) != 0)
            {
                continue;
            }

            int j = i | bit;
            Complex a = amp[i];
            Complex b = amp[j];
            if (hadamard)
            {
                amp[i] = (a + b) * s;
                amp[j] = (a - b) * s;
            }
            else
            {
                amp[i] = b;
                amp[j] = a;
            }
        }
    }

    private void ApplyCnot(Complex[] amp, int control, int target)
    {
        int cBit = Bit(control);
        int tBit = Bit(target);
        for (int i = 0; i < amp.Length; i++)
        {
            if ((i & cBit) == 0 || (i & tBit) != 0)
            {
                continue;
            }

            int j = i | tBit;
            (amp[i], amp[j]) = (amp[j], amp[i]);
        }
    }

    private (double X, double Y, double Z) BlochOf(Complex[] amp, int wire)
    {
        int bit = Bit(wire);
        double p0 = 0;
        Complex coh = Complex.Zero;
        for (int i = 0; i < amp.Length; i++)
        {
            if ((i & bit) != 0)
            {
                continue;
            }

            p0 += amp[i].MagnitudeSquared;
            coh += amp[i].Conjugate * amp[i | bit];
        }

        return (2 * coh.Real, 2 * coh.Imaginary, 2 * p0 - 1);
    }

    private int Bit(int wire) => 1 << (WireCount - 1 - wire);

    private static Qubit QubitOf(Start start) => start switch
    {
        Start.One => Qubit.One,
        Start.Plus => Qubit.Plus,
        Start.Minus => Qubit.Minus,
        _ => Qubit.Zero,
    };

    private string LabelOf(int wire, int column) => _cells[wire, column] switch
    {
        Op.H => "H",
        Op.X => "X",
        Op.Control => "CX",
        Op.Target => "CX",
        Op.Sphere => "sphere",
        Op.Live => "live",
        Op.OnOff => "on",
        Op.Amps => "amps",
        _ => "",
    };

    private static Complex[] PhaseLocked(Complex[] amp)
    {
        int best = 0;
        double bestMag = 0;
        for (int i = 0; i < amp.Length; i++)
        {
            double mag = amp[i].MagnitudeSquared;
            if (mag > bestMag)
            {
                bestMag = mag;
                best = i;
            }
        }

        Complex pivot = amp[best];
        double length = pivot.Magnitude;
        if (length < 1e-12)
        {
            return amp;
        }

        Complex turn = new(pivot.Real / length, -pivot.Imaginary / length);
        var locked = new Complex[amp.Length];
        for (int i = 0; i < amp.Length; i++)
        {
            locked[i] = amp[i] * turn;
        }

        return locked;
    }

    public static string FormatAmplitudes(Complex[] amp)
    {
        (int columns, int rows) = MatrixShape(amp.Length);
        int colBits = 0;
        int rowBits = 0;
        int c = columns;
        int r = rows;
        while (c > 1)
        {
            c >>= 1;
            colBits++;
        }

        while (r > 1)
        {
            r >>= 1;
            rowBits++;
        }

        var lines = new List<string>();
        for (int row = 0; row < rows; row++)
        {
            for (int column = 0; column < columns; column++)
            {
                int index = MatrixIndex(row, column, columns, colBits + rowBits);
                Complex value = index < amp.Length ? amp[index] : Complex.Zero;
                string name = Convert.ToString(index, 2).PadLeft(Math.Max(1, colBits + rowBits), '0');
                lines.Add($"|{name}> {value}  P={value.MagnitudeSquared:0.000}");
            }
        }

        return string.Join('\n', lines);
    }

    private static double[] BasisOf(Complex[] amp)
    {
        var chances = new double[amp.Length];
        for (int i = 0; i < amp.Length; i++)
        {
            chances[i] = amp[i].MagnitudeSquared;
        }

        return chances;
    }

    private static string FormatChances(double[] chances)
    {
        int bits = 0;
        int n = chances.Length;
        while ((1 << bits) < n)
        {
            bits++;
        }

        var lines = new string[n];
        for (int i = 0; i < n; i++)
        {
            string name = Convert.ToString(i, 2).PadLeft(Math.Max(1, bits), '0');
            lines[i] = $"P({name})={chances[i]:0.000}";
        }

        return string.Join('\n', lines);
    }

    private string StateOf(Complex[] amp, int wire)
    {
        (double x, double y, double z) = BlochOf(amp, wire);
        double p0 = (1 + z) * 0.5;
        string chances = $"P(0)={p0:0.000}  P(1)={1 - p0:0.000}";
        double length = Math.Sqrt(x * x + y * y + z * z);
        if (length < 0.97)
        {
            return $"Mixed. {chances}\nBloch ({x:0.00}, {y:0.00}, {z:0.00})";
        }

        Qubit qubit = Qubit.FromBloch(Math.Acos(Math.Clamp(z, -1, 1)), Math.Atan2(y, x));
        return $"{qubit}\n{chances}";
    }

    private static string TipOf(Op op, int wire) => op switch
    {
        Op.H => "Hadamard on this wire. A sure 0 becomes a fair mix, and the arrow lies on the equator.",
        Op.X => "Pauli-X on this wire. Sure 0 and sure 1 trade places.",
        Op.Control => "CNOT control. When this wire is 1, the next wire flips.",
        Op.Target => "CNOT target. It flips when the control wire is 1.",
        Op.Sphere => $"Bloch sphere for q{wire} after the gates to the left in this column. Only a dropped sphere is drawn.",
        _ => "",
    };

    private bool TryCnot(int column, out int control, out int target)
    {
        control = -1;
        target = -1;
        for (int wire = 0; wire < WireCount; wire++)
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

    private void ClearCnot(int column)
    {
        for (int wire = 0; wire < WireCount; wire++)
        {
            if (_cells[wire, column] is Op.Control or Op.Target)
            {
                _cells[wire, column] = Op.Empty;
            }
        }
    }

    private bool Inside(int wire, int column) =>
        wire >= 0 && wire < WireCount && column >= 0 && column < ColumnCount;

    private void CopyInto(Op[,] next)
    {
        int wires = Math.Min(WireCount, next.GetLength(0));
        int columns = Math.Min(ColumnCount, next.GetLength(1));
        for (int wire = 0; wire < wires; wire++)
        {
            for (int column = 0; column < columns; column++)
            {
                next[wire, column] = _cells[wire, column];
            }
        }
    }

    private List<string> Recipe()
    {
        var recipe = new List<string>();
        for (int column = 0; column < ColumnCount; column++)
        {
            if (TryCnot(column, out _, out _))
            {
                recipe.Add("CX");
            }

            for (int wire = 0; wire < WireCount; wire++)
            {
                if (_cells[wire, column] == Op.H)
                {
                    recipe.Add("H");
                }
                else if (_cells[wire, column] == Op.X)
                {
                    recipe.Add("X");
                }
            }
        }

        return recipe;
    }
}
