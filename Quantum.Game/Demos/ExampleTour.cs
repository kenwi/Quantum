using Quantum.Amplitudes;
using Quantum.Gates;
using Quantum.Qubits;
using Quantum.Register;
using Quantum.State;

namespace Quantum.Demos;

/// <summary>
/// Walks the hello-world beats with live Quantum state. Auto-advances until the user
/// pauses or steps manually; amplitudes can be edited and the 3D view updates immediately.
/// </summary>
public sealed class ExampleTour
{
    private readonly List<ExampleStep> _steps;
    private readonly List<Qubit> _live = [];
    private readonly List<string> _labels = [];
    private readonly List<string?> _badges = [];
    private int _index;
    private float _elapsed;
    private bool _paused;
    private bool _edited;
    private bool _showEli5;
    private bool _showHelp;
    private bool _showHud = true;
    private int _active;
    private string? _outcomeNote;
    private StateVector? _vector;
    private readonly List<IQubit?> _preceding = [];
    private bool _showShots;
    private int _shotWire;
    private int _shot0;
    private int _shot1;
    private int _shotSeed = 42;
    private bool _motionActive;
    private bool _motionHold;
    private int _motionIndex;
    private float _motionT;
    private BlochVector _motionFrom;
    private BlochVector _motionTo;
    private IGate? _pendingGate;

    public ExampleTour()
    {
        _steps = BuildSteps();
        Enter(0, pause: false);
    }

    public int Index => _index;
    public int Count => _steps.Count;
    public bool Paused => _paused;
    public bool Edited => _edited;
    public bool ShowEli5 => _showEli5;
    public bool ShowHelp => _showHelp;
    public bool ShowHud => _showHud;
    public bool PopupOpen => _showEli5 || _showHelp;
    public int ActiveQubit => _active;
    public int LiveCount => _live.Count;
    public ExampleStep Current => _steps[_index];
    public float HoldProgress =>
        Current.HoldSeconds <= 0f || _paused ? 0f : Math.Clamp(_elapsed / Current.HoldSeconds, 0f, 1f);

    public void TogglePause()
    {
        _paused = !_paused;
        if (!_paused)
        {
            _elapsed = 0f;
        }
    }

    public void Pause() => _paused = true;

    public void Resume()
    {
        _paused = false;
        _elapsed = 0f;
    }

    public void ToggleEli5()
    {
        _showEli5 = !_showEli5;
        if (_showEli5)
        {
            _showHelp = false;
            _showHud = true;
        }
    }

    public void SetEli5(bool show)
    {
        _showEli5 = show;
        if (show)
        {
            _showHelp = false;
            _showHud = true;
        }
    }

    public void ToggleHelp()
    {
        _showHelp = !_showHelp;
        if (_showHelp)
        {
            _showEli5 = false;
            _showHud = true;
        }
    }

    public void SetHelp(bool show)
    {
        _showHelp = show;
        if (show)
        {
            _showEli5 = false;
            _showHud = true;
        }
    }

    public void ToggleHud()
    {
        _showHud = !_showHud;
        if (!_showHud)
        {
            _showEli5 = false;
            _showHelp = false;
        }
    }

    public void SetHud(bool show)
    {
        _showHud = show;
        if (!show)
        {
            _showEli5 = false;
            _showHelp = false;
        }
    }

    public void Next() => Enter((_index + 1) % _steps.Count, pause: true);

    public void Previous() => Enter((_index - 1 + _steps.Count) % _steps.Count, pause: true);

    public void Reset() => Enter(0, pause: true);

    public void JumpTo(int index)
    {
        if (_steps.Count == 0)
        {
            return;
        }

        Enter((index % _steps.Count + _steps.Count) % _steps.Count, pause: true);
    }

    /// <summary>Re-run the current example's setup (discards interactive edits).</summary>
    public void ReloadStep() => Enter(_index, pause: true);

    public void SelectQubit(int index)
    {
        if (_live.Count == 0)
        {
            return;
        }

        _active = Math.Clamp(index, 0, _live.Count - 1);
    }

    public void CycleQubit(int delta)
    {
        if (_live.Count == 0)
        {
            return;
        }

        _active = (_active + delta + _live.Count) % _live.Count;
    }

    public void GetActiveBloch(out double theta, out double phi) =>
        GetActiveBloch(out theta, out phi, out _);

    public void GetActiveBloch(out double theta, out double phi, out bool phiDefined)
    {
        if (_live.Count == 0)
        {
            theta = 0;
            phi = 0;
            phiDefined = false;
            return;
        }

        _live[_active].GetBlochAngles(out theta, out phi, out phiDefined);
    }

    public void SetActiveBloch(double theta, double phi)
    {
        if (_live.Count == 0)
        {
            return;
        }

        CommitMotion();
        _vector = null;
        _live[_active] = Qubit.FromBloch(theta, phi);
        if (_active < _badges.Count)
        {
            _badges[_active] = null;
        }

        _edited = true;
        _paused = true;
        _outcomeNote = "Live edit: Bloch angles -> amplitudes (normalized). 3D updates from state.";
    }

    public void NudgeTheta(double delta)
    {
        GetActiveBloch(out double theta, out double phi);
        SetActiveBloch(theta + delta, phi);
    }

    public void NudgePhi(double delta)
    {
        GetActiveBloch(out double theta, out double phi, out bool phiDefined);
        if (!phiDefined)
        {
            return;
        }

        SetActiveBloch(theta, phi + delta);
    }

    public void ApplyGate(IGate gate)
    {
        if (_live.Count == 0)
        {
            return;
        }

        CommitMotion();
        BlochVector from = CurrentBloch(_active);
        if (_vector is not null)
        {
            _vector.Apply(_active, gate);
            SyncFromVector();
            BeginMotion(from, CurrentBloch(_active), commitLater: false);
        }
        else
        {
            Qubit next = gate.Apply(_live[_active].Clone());
            _pendingGate = gate;
            BeginMotion(from, BlochVector.FromQubit(next), commitLater: true);
        }

        StampBadge(gate);
        _edited = true;
        _paused = true;
        _outcomeNote = $"Applied {GateName(gate)} to {_labels[_active]}.";
    }

    public void ApplyGlobalPhase()
    {
        if (_live.Count == 0)
        {
            return;
        }

        CommitMotion();
        var factor = new Complex(0, 1);
        if (_vector is not null)
        {
            _vector.MultiplyGlobal(factor);
            SyncFromVector();
        }
        else
        {
            _live[_active] = _live[_active].WithGlobalPhase(factor);
        }

        _edited = true;
        _paused = true;
        _outcomeNote = "Global phase times i. Both rings turn. The arrow and the columns stay.";
    }

    public void ApplyCnot()
    {
        CommitMotion();
        if (_vector is null || _live.Count < 2)
        {
            _paused = true;
            _outcomeNote = "CNOT needs the two-qubit vector. Open the register or the Bell slide.";
            return;
        }

        int control = _active;
        int target = control == 0 ? 1 : 0;
        Cnot.Apply(_vector, control, target);
        SyncFromVector();
        if (_active < _badges.Count)
        {
            _badges[_active] = "CX";
        }

        _edited = true;
        _paused = true;
        _outcomeNote = _vector.TryProduct(out _, out _)
            ? $"CNOT control {_labels[control]} target {_labels[target]}. The pair still factors."
            : $"CNOT control {_labels[control]} target {_labels[target]}. The four bars no longer factor.";
    }

    /// <summary>
    /// Collapse copies of the current wire. The live arrow stays put.
    /// </summary>
    public void MeasureMany(int count = 80)
    {
        CommitMotion();
        if (_live.Count == 0)
        {
            return;
        }

        var random = new Random(_shotSeed++);
        int zeros = 0;
        for (int i = 0; i < count; i++)
        {
            int bit = SampleActive(random);
            if (bit == 0)
            {
                zeros++;
            }
        }

        _shotWire = _active;
        _shot0 = zeros;
        _shot1 = count - zeros;
        _showShots = true;
        _paused = true;
        _outcomeNote = $"Measured {count} copies. 0 came up {zeros} times, 1 came up {count - zeros} times.";
    }

    public void MeasureActive()
    {
        if (_live.Count == 0)
        {
            return;
        }

        CommitMotion();
        int outcome;
        bool partner = false;
        if (_vector is not null)
        {
            int other = _active == 0 ? 1 : 0;
            bool factored = _vector.TryProduct(out _, out _);
            outcome = _vector.Measure(_active, new Random());
            SyncFromVector();
            partner = !factored || _live.Count > 1;
            if (factored)
            {
                partner = false;
            }
        }
        else
        {
            outcome = _live[_active].Measure();
        }

        if (_active < _badges.Count)
        {
            _badges[_active] = "M";
        }

        _edited = true;
        _paused = true;
        _outcomeNote = partner
            ? $"Measured {_labels[_active]} -> {outcome}. The other wire collapsed to the same bit."
            : $"Measured {_labels[_active]} -> {outcome}. State collapsed to |{outcome}>.";
    }

    /// <summary>Hold a great-circle preview without committing the gate. Used for stills.</summary>
    public void FreezeMotion(IGate gate, float t)
    {
        if (_live.Count == 0 || _vector is not null)
        {
            return;
        }

        Qubit before = _live[_active].Clone();
        Qubit after = gate.Apply(before.Clone());
        _motionFrom = BlochVector.FromQubit(before);
        _motionTo = BlochVector.FromQubit(after);
        _motionT = Math.Clamp(t, 0f, 1f);
        _motionIndex = _active;
        _motionActive = true;
        _motionHold = true;
        _pendingGate = null;
    }

    public void Update(float deltaTime)
    {
        TickMotion(deltaTime);
        if (_paused)
        {
            return;
        }

        _elapsed += deltaTime;
        if (_elapsed >= Current.HoldSeconds)
        {
            // Auto-advance keeps playing (does not force pause).
            Enter((_index + 1) % _steps.Count, pause: false);
        }
    }

    public SceneState BuildScene()
    {
        var views = new List<QubitView>(_live.Count);
        for (int i = 0; i < _live.Count; i++)
        {
            bool mixed = _vector is not null && !_vector.TryProduct(out _, out _);
            double? column0 = null;
            double? column1 = null;
            if (mixed && _vector is not null)
            {
                var reduced = _vector.Reduced(i);
                column0 = reduced.P0;
                column1 = reduced.P1;
            }

            views.Add(new QubitView
            {
                Label = i < _labels.Count ? _labels[i] : $"q[{i}]",
                Qubit = _live[i],
                GateBadge = i < _badges.Count ? _badges[i] : null,
                Preceding = i < _preceding.Count ? _preceding[i] : null,
                Mixed = mixed,
                Column0 = column0,
                Column1 = column1,
            });
        }

        GetActiveBloch(out double theta, out double phi, out bool phiDefined);

        return new SceneState
        {
            Title = Current.Title,
            Subtitle = Current.Subtitle,
            Explanation = Current.Explanation,
            Eli5 = Current.Eli5,
            Qubits = views,
            OutcomeNote = _outcomeNote,
            ExampleIndex = _index,
            ExampleCount = _steps.Count,
            Paused = _paused,
            Edited = _edited,
            ShowEli5 = _showEli5,
            ShowHelp = _showHelp,
            ShowHud = _showHud,
            ActiveQubit = _active,
            Theta = theta,
            Phi = phi,
            PhiDefined = phiDefined,
            HoldProgress = HoldProgress,
            Joint = _vector is null
                ? null
                : [_vector.Probability(0), _vector.Probability(1), _vector.Probability(2), _vector.Probability(3)],
            ShowShots = _showShots,
            ShotWire = _shotWire,
            Shot0 = _shot0,
            Shot1 = _shot1,
            MotionActive = _motionActive,
            MotionIndex = _motionIndex,
            MotionT = _motionT,
            MotionFrom = _motionFrom,
            MotionTo = _motionTo,
        };
    }

    private void Enter(int index, bool pause)
    {
        _index = index;
        _elapsed = 0f;
        _paused = pause;
        _edited = false;
        _outcomeNote = null;
        _active = 0;
        _live.Clear();
        _labels.Clear();
        _badges.Clear();
        _preceding.Clear();
        _vector = null;
        _showShots = false;
        _motionActive = false;
        _motionHold = false;
        _pendingGate = null;
        Current.OnEnter?.Invoke();
    }

    private void SetLive(params (string Label, Qubit Bit, string? Badge)[] qubits)
    {
        _live.Clear();
        _labels.Clear();
        _badges.Clear();
        _preceding.Clear();
        _vector = null;
        foreach ((string label, Qubit bit, string? badge) in qubits)
        {
            _labels.Add(label);
            _live.Add(bit.Clone());
            _badges.Add(badge);
            _preceding.Add(null);
        }

        _active = 0;
    }

    private void SetPair(string label0, Qubit q0, string? badge0, string label1, Qubit q1, string? badge1)
    {
        SetLive((label0, q0, badge0), (label1, q1, badge1));
        _vector = StateVector.FromProduct(_live[0], _live[1]);
    }

    private void SetBell()
    {
        SetLive(("q[0]", Qubit.Plus, "H"), ("q[1]", Qubit.Zero, "CX"));
        _vector = StateVector.Bell;
        SyncFromVector();
    }

    private void ShowPreparedShots(int wire)
    {
        _active = wire;
        bool paused = _paused;
        MeasureMany();
        _paused = paused;
        _edited = false;
        _outcomeNote = null;
    }

    private void SyncFromVector()
    {
        if (_vector is null)
        {
            return;
        }

        if (_vector.TryProduct(out Qubit q0, out Qubit q1))
        {
            _live[0] = q0;
            _live[1] = q1;
            return;
        }

        _live[0] = Qubit.Zero;
        _live[1] = Qubit.Zero;
    }

    private BlochVector CurrentBloch(int index)
    {
        if (_vector is not null)
        {
            (double _, double _, double x, double y, double z) = _vector.Reduced(index);
            return new BlochVector((float)x, (float)y, (float)z);
        }

        return BlochVector.FromQubit(_live[index]);
    }

    private void BeginMotion(BlochVector from, BlochVector to, bool commitLater)
    {
        if (from.Length < 0.9f || to.Length < 0.9f)
        {
            _motionActive = false;
            if (commitLater && _pendingGate is not null)
            {
                CommitMotion();
            }

            return;
        }

        _motionFrom = from;
        _motionTo = to;
        _motionT = 0f;
        _motionIndex = _active;
        _motionActive = true;
        _motionHold = false;
        if (!commitLater)
        {
            _pendingGate = null;
        }
    }

    private void TickMotion(float deltaTime)
    {
        if (!_motionActive || _motionHold)
        {
            return;
        }

        _motionT += deltaTime / 0.85f;
        if (_motionT >= 1f)
        {
            _motionT = 1f;
            _motionActive = false;
            CommitMotion();
        }
    }

    private void CommitMotion()
    {
        if (_pendingGate is null)
        {
            _motionActive = _motionHold && _motionActive;
            return;
        }

        IGate gate = _pendingGate;
        _pendingGate = null;
        _motionActive = false;
        _live[_active] = gate.Apply(_live[_active]);
    }

    private int SampleActive(Random random)
    {
        if (_vector is not null)
        {
            StateVector copy = _vector.Clone();
            return copy.Measure(_active, random);
        }

        return _live[_active].Clone().Measure(random);
    }

    private void StampBadge(IGate gate)
    {
        if (_active >= _badges.Count)
        {
            return;
        }

        _badges[_active] = gate switch
        {
            PauliX => "X",
            PauliY => "Y",
            PauliZ => "Z",
            Hadamard => "H",
            _ => null,
        };
    }

    private static string GateName(IGate gate) => gate switch
    {
        PauliX => "Pauli-X",
        PauliY => "Pauli-Y",
        PauliZ => "Pauli-Z",
        Hadamard => "Hadamard",
        _ => gate.GetType().Name,
    };

    private List<ExampleStep> BuildSteps()
    {
        return
        [
            new ExampleStep
            {
                Title = "Basis |0>",
                Subtitle = "The sure 0 state",
                Explanation = "alpha=1, beta=0. Arrow straight up (called +Z). P(0)=1.",
                Eli5 =
                    "A qubit can be a sure 0 or a sure 1, like a bit that is definitely 0 or definitely 1. " +
                    "Here it is sure 0. The arrow on the sphere points straight up. The arrow stays on the surface.\n\n" +
                    "If you measure now, you always get 0. The tall blue column is that certainty.\n\n" +
                    "Drag the theta slider from the left (arrow up, sure 0) toward the right (arrow down, sure 1).",
                HoldSeconds = 12f,
                OnEnter = () => SetLive(("q0", Qubit.Zero, null)),
            },
            new ExampleStep
            {
                Title = "Basis |1>",
                Subtitle = "The sure 1 state",
                Explanation = "alpha=0, beta=1. Arrow straight down. P(1)=1.",
                Eli5 =
                    "Same idea, now sure 1. The arrow points straight down. Measure and you always get 1.",
                HoldSeconds = 12f,
                OnEnter = () => SetLive(("q0", Qubit.One, null)),
            },
            new ExampleStep
            {
                Title = "H on |1>",
                Subtitle = "One Hadamard, far side of the equator",
                Explanation = "H|1> = (|0>-|1>)/sqrt(2). Arrow on -X. Columns still equal.",
                Eli5 =
                    "Sure 1 was the previous picture. One Hadamard moves that arrow to the far side of the equator. " +
                    "The columns are equal, so a measurement is still fifty-fifty. " +
                    "The minus sign is why this arrow is not on the red +X cap. " +
                    "Press H once more and the next slide's landing appears: sure 1 again.",
                HoldSeconds = 14f,
                OnEnter = () => SetLive(("H|1>", Qubit.One.Apply(Hadamard.Instance), "H")),
            },
            new ExampleStep
            {
                Title = "H then H on |1>",
                Subtitle = "The path returns to sure 1",
                Explanation = "The second H undoes the first. Arrow down, same as sure 1.",
                Eli5 =
                    "This is the landing, after you have seen the middle. Two Hadamards bring sure 1 back to sure 1. " +
                    "The previous slide was that middle: arrow on the far equator, columns still equal. " +
                    "Press H here to go out to that middle. Press H again and the arrow comes back down.",
                HoldSeconds = 16f,
                OnEnter = () => SetLive(("H H|1>", Qubit.One.Apply(Hadamard.Instance).Apply(Hadamard.Instance), null)),
            },
            new ExampleStep
            {
                Title = "Pauli-X on |0>",
                Subtitle = "Quantum NOT",
                Explanation = "X swaps the two amplitudes. Sure 0 and sure 1 trade places.",
                Eli5 =
                    "This picture is already the result: sure 1, arrow down. Press the X button and the arrow travels on the sphere back to sure 0. " +
                    "It stays on the surface the whole way. Press X again and it comes back down.",
                HoldSeconds = 14f,
                OnEnter = () => SetLive(("after X", Qubit.Zero.Apply(PauliX.Instance), "X")),
            },
            new ExampleStep
            {
                Title = "2) Hadamard |0>",
                Subtitle = "Equal superposition",
                Explanation = "H|0> = (|0>+|1>)/sqrt(2). Bloch vector on +X. Born: P(0)=P(1)=1/2.",
                Eli5 =
                    "Hadamard turns sure 0 into a fair mix of 0 and 1. The arrow lies on the equator. " +
                    "The two columns are the same height, so a measurement is fifty-fifty. " +
                    "Both chances are really in the state. The sphere is not hiding a finished 0 or 1. " +
                    "Only the M button picks one and replaces the mix with that sure state. " +
                    "Reload starts you on the equator. Press the H button once and the arrow goes straight up, back to sure 0. " +
                    "Press H again and you return to this fifty-fifty picture. Use the on-screen H button. The H key opens Help.\n\n" +
                    "While the mix is live, drag phi to spin the tip around the equator without changing the column heights. " +
                    "Phi does this only away from the poles. If the arrow is straight up or straight down, phi has nothing to spin.",
                HoldSeconds = 16f,
                OnEnter = () =>
                {
                    SetLive(("H|0>", Qubit.Zero.Apply(Hadamard.Instance), "H"));
                    ShowPreparedShots(0);
                },
            },
            new ExampleStep
            {
                Title = "Before and after",
                Subtitle = "The fair mix and the collapsed result",
                Explanation = "Left is the mix. Right is one frozen draw: sure 1. Press M on the left to collapse it.",
                Eli5 =
                    "Collapse is a change, so both pictures are on screen. " +
                    "The left arrow lies on the equator and the columns are equal. " +
                    "The right arrow is down and only the pink column is left. That is one draw, and this seed always draws 1. " +
                    "Press M while the left wire is selected and that mix snaps to a pole. The right wire stays the frozen example.",
                HoldSeconds = 16f,
                OnEnter = () =>
                {
                    Qubit after = Qubit.Plus.Clone();
                    after.Measure(new Random(42));
                    SetLive(("before", Qubit.Plus, null), ("after", after, "M"));
                    _outcomeNote = "Left is still the mix. Right is the frozen draw of 1.";
                },
            },
            new ExampleStep
            {
                Title = "Unequal chances",
                Subtitle = "P(0) = 0.75 and P(1) = 0.25",
                Explanation = "The arrow sits between the pole and the equator. Blue is three times pink.",
                Eli5 =
                    "A qubit is not only sure 0, sure 1, or a fair coin. " +
                    "Here the blue column is three times the pink one, so 0 is the more common result. " +
                    "The tally beside the columns is many fresh draws of this same state. " +
                    "One draw can still be 1. The tall column is the long run.",
                HoldSeconds = 16f,
                OnEnter = () =>
                {
                    SetLive(("3:1", Qubit.ThreeToOne, null));
                    ShowPreparedShots(0);
                },
            },
            new ExampleStep
            {
                Title = "|+> and |->",
                Subtitle = "Same columns, opposite arrows",
                Explanation = "P(+) is 1 on the left and 0 on the right. P(0) is one half on both.",
                Eli5 =
                    "Both wires are fair mixes, so the computational columns match. " +
                    "P(+) is the chance of the plus outcome. It is 1 for the arrow on +X and 0 for the arrow on -X. " +
                    "Phase does change a measurement. It changes this one, not the 0-and-1 columns. " +
                    "Tab selects a wire. Drag phi and that arrow walks the equator.",
                HoldSeconds = 16f,
                OnEnter = () => SetLive(("|+>", Qubit.Plus, null), ("|->", Qubit.Minus, null)),
            },
            new ExampleStep
            {
                Title = "Interference",
                Subtitle = "H on |+> and H on |->",
                Explanation = "Left lands on sure 0. Right lands on sure 1. Faded columns are the mix before H.",
                Eli5 =
                    "Same column heights, opposite arrows, and Hadamard sends them to opposite poles. " +
                    "The faded pair behind each result is the fifty-fifty mix that was there before the gate. " +
                    "The solid column is where that mix landed. Phase was the whole difference.",
                HoldSeconds = 18f,
                OnEnter = () =>
                {
                    SetLive(("H|+>", Qubit.Zero, "H"), ("H|->", Qubit.One, "H"));
                    _preceding[0] = Qubit.Plus;
                    _preceding[1] = Qubit.Minus;
                },
            },
            new ExampleStep
            {
                Title = "Pauli-Z on |+>",
                Subtitle = "A phase flip",
                Explanation = "Z sends +X to -X. The columns stay equal.",
                Eli5 =
                    "X does not move a fair mix that already points along the red axis. Z does. " +
                    "The arrow goes from the red +X cap to the opposite side, and the columns do not change height. " +
                    "That is a phase flip. Press Z to watch the arrow travel on the sphere.",
                HoldSeconds = 14f,
                OnEnter = () => SetLive(("Z|+>", Qubit.Plus.Apply(PauliZ.Instance), "Z")),
            },
            new ExampleStep
            {
                Title = "Pauli-Y on |0>",
                Subtitle = "An imaginary amplitude",
                Explanation = "Y|0> = i|1>. The arrow is still sure 1. i on the only amplitude is global phase.",
                Eli5 =
                    "Y is the third Pauli. Y on sure 0 produces i times sure 1. " +
                    "The arrow does not go to the green axis. With only one amplitude, i is a global phase, so the arrow matches sure 1. " +
                    "The pink ring sits at a right angle because of that factor i. The green axis is the next slide.",
                HoldSeconds = 16f,
                OnEnter = () => SetLive(("Y|0>", Qubit.Zero.Apply(PauliY.Instance), "Y")),
            },
            new ExampleStep
            {
                Title = "|+i>",
                Subtitle = "The green axis",
                Explanation = "(|0> + i|1>) / sqrt(2). Columns equal. The beta ring is at a right angle.",
                Eli5 =
                    "This fair mix is not on the red axis. The arrow points along the green axis, which is the imaginary direction. " +
                    "The columns are still equal. The ring on beta sits a quarter turn from the ring on alpha. " +
                    "Phase is a place on the sphere, not only a minus sign.",
                HoldSeconds = 16f,
                OnEnter = () => SetLive(("|+i>", Qubit.PlusI, null)),
            },
            new ExampleStep
            {
                Title = "Global phase",
                Subtitle = "Both amplitudes times i",
                Explanation = "The rings turn together. The arrow and the columns do not move.",
                Eli5 =
                    "The rings and the arrow are not the same fact. " +
                    "This state is |+> multiplied by i, so both rings have turned by a right angle and the arrow is still on +X. " +
                    "Press Phase to multiply by i again. A shared twist is invisible on the sphere and visible on the rings.",
                HoldSeconds = 16f,
                OnEnter = () => SetLive(("i|+>", Qubit.Plus.WithGlobalPhase(new Complex(0, 1)), null)),
            },
            new ExampleStep
            {
                Title = "Joint chances",
                Subtitle = "Four bars for a product",
                Explanation = "q0 is H|0>, q1 is |1>. Bars: P(00)=0, P(01)=1/2, P(10)=0, P(11)=1/2.",
                Eli5 =
                    "Two spheres show two separate coins. The four bars show the pair. " +
                    "q0 is a fair mix and q1 is sure 1, so the pair is never 00 or 10, and 01 and 11 each have chance one half. " +
                    "Those bars are what an entangled state will break. Press CX to tangle this pair.",
                HoldSeconds = 18f,
                OnEnter = () => SetPair(
                    "q[0]",
                    Qubit.Zero.Apply(Hadamard.Instance),
                    "H",
                    "q[1]",
                    Qubit.One,
                    null),
            },
            new ExampleStep
            {
                Title = "Bell pair",
                Subtitle = "(|00> + |11>) / sqrt(2)",
                Explanation = "Bars are 1/2, 0, 0, 1/2. The spheres have no arrow. Measuring one wire sets the other.",
                Eli5 =
                    "This pair does not factor into two arrows, so each sphere is drawn without one. " +
                    "The bars are 1/2, 0, 0, 1/2: the bits match, and each match is equally likely. " +
                    "Press M. The measured wire becomes sure, and the other wire collapses to the same bit. " +
                    "That is the whole lesson. Teleportation and search come later.",
                HoldSeconds = 18f,
                OnEnter = () => SetBell(),
            },
        ];
    }
}
