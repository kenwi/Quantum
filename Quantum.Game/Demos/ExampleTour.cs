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
    private int _spanStart;
    private int[]? _pairCounts;
    private bool _teleport;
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
        if (_teleport)
        {
            RunTeleport(theta, phi);
            _edited = true;
            _paused = true;
            return;
        }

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
        if (InSpan(_active) && _vector is not null)
        {
            _vector.Apply(Local(_active), gate);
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

        if (!InSpan(_active))
        {
            _paused = true;
            _outcomeNote = "Select a wire in the pair, then press CX.";
            return;
        }

        int control = Local(_active);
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
            ? $"CNOT control {_labels[_spanStart + control]} target {_labels[_spanStart + target]}. The pair still factors."
            : $"CNOT control {_labels[_spanStart + control]} target {_labels[_spanStart + target]}. The four bars no longer factor.";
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

        if (_vector is not null && !_vector.TryProduct(out _, out _))
        {
            TallyPairs(count);
            _paused = true;
            _outcomeNote = PairNote(count);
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
        if (InSpan(_active) && _vector is not null)
        {
            bool factored = _vector.TryProduct(out _, out _);
            outcome = _vector.Measure(Local(_active), new Random());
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
            StateVector? vector = _vector;
            bool mixed = vector is not null && i >= _spanStart && i < _spanStart + 2 && !vector.TryProduct(out _, out _);
            double? column0 = null;
            double? column1 = null;
            if (mixed && vector is not null)
            {
                var reduced = vector.Reduced(i - _spanStart);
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
            JointWire = _spanStart,
            PairCounts = _pairCounts,
            Recipe = Current.Recipe,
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
        _spanStart = 0;
        _pairCounts = null;
        _teleport = false;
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
        _spanStart = 0;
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
        TallyPairs(200);
    }

    /// <summary>Ask both wires the red-axis question. For the Bell pair the answers agree.</summary>
    public void AskRedAxis()
    {
        CommitMotion();
        if (_vector is null || _vector.TryProduct(out _, out _))
        {
            if (Current.Title is "Bell pair" or "Red-axis answers")
            {
                SetBell();
            }
            else
            {
                _paused = true;
                _outcomeNote = "The red-axis question needs an entangled pair. Open the Bell slide.";
                return;
            }
        }

        StateVector pair = _vector ?? StateVector.Bell;
        pair.Apply(0, Hadamard.Instance);
        pair.Apply(1, Hadamard.Instance);
        _vector = pair;
        var random = new Random(3);
        int a = _vector.Measure(0, random);
        int b = _vector.Measure(1, random);
        SyncFromVector();
        _badges[_spanStart] = "H";
        _badges[_spanStart + 1] = "M";
        _pairCounts = null;
        _edited = true;
        _paused = true;
        _outcomeNote = a == b
            ? $"Red-axis answers agreed: both {a}. A shared classical bit cannot fake this."
            : $"Red-axis answers differed: {a} and {b}.";
    }

    private void TallyPairs(int count)
    {
        if (_vector is null)
        {
            return;
        }

        int[] bins = new int[4];
        var random = new Random(7);
        for (int n = 0; n < count; n++)
        {
            double roll = random.NextDouble();
            double acc = 0;
            int pick = 3;
            for (int i = 0; i < 4; i++)
            {
                acc += _vector.Probability(i);
                if (roll <= acc)
                {
                    pick = i;
                    break;
                }
            }

            bins[pick]++;
        }

        _pairCounts = bins;
        _showShots = false;
    }

    private string PairNote(int count)
    {
        int[] bins = _pairCounts ?? [0, 0, 0, 0];
        return $"Drew the pair {count} times. 00 {bins[0]}, 01 {bins[1]}, 10 {bins[2]}, 11 {bins[3]}.";
    }

    private void RunTeleport(double theta, double phi)
    {
        Qubit message = Qubit.FromBloch(theta, phi);
        (int messageBit, int aliceBit, Qubit bob) = ThreeQubit.Teleport(message, new Random(1));
        string correction = (aliceBit, messageBit) switch
        {
            (0, 0) => "I",
            (1, 0) => "X",
            (0, 1) => "Z",
            _ => "XZ",
        };
        SetLive(
            ("message", message, "M"),
            ("Alice", aliceBit == 0 ? Qubit.Zero : Qubit.One, "M"),
            ("Bob", bob, correction));
        _teleport = true;
        _active = 0;
        _outcomeNote =
            $"Message bit {messageBit}, Alice bit {aliceBit}. Bob gets {correction}. His arrow matches the message.";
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

        int a = _spanStart;
        int b = _spanStart + 1;
        if (b >= _live.Count)
        {
            return;
        }

        if (_vector.TryProduct(out Qubit q0, out Qubit q1))
        {
            _live[a] = q0;
            _live[b] = q1;
            return;
        }

        _live[a] = Qubit.Zero;
        _live[b] = Qubit.Zero;
    }

    private bool InSpan(int index) =>
        _vector is not null && index >= _spanStart && index < _spanStart + 2;

    private int Local(int index) => index - _spanStart;

    private BlochVector CurrentBloch(int index)
    {
        if (InSpan(index) && _vector is not null)
        {
            (double _, double _, double x, double y, double z) = _vector.Reduced(Local(index));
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
            int wire = InSpan(_active) ? Local(_active) : 0;
            return copy.Measure(wire, random);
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
            PhaseS => "S",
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
                    "This is sure 0, like a bit that is definitely 0. The arrow points straight up. The tall blue column is the chance of 0, and it is full, so M always returns 0. There is no pink column, because the chance of 1 is zero. The panel line P0 matches that blue column. Ignore P(+) on this slide. It is a different question, answered later, and here it reads one half even though M is certain. Drag theta from the left (arrow up) toward the right (arrow down) to tip the arrow toward sure 1.",
                HoldSeconds = 12f,
                OnEnter = () => SetLive(("q0", Qubit.Zero, null)),
            },
            new ExampleStep
            {
                Title = "Basis |1>",
                Subtitle = "The sure 1 state",
                Explanation = "alpha=0, beta=1. Arrow straight down. P(1)=1.",
                Eli5 =
                    "This is sure 1. The arrow points straight down. The pink column is full, so M always returns 1. There is no blue column. Trust P1 on the panel, not P(+). P(+) is one half here and is not the question M asks.",
                HoldSeconds = 12f,
                OnEnter = () => SetLive(("q0", Qubit.One, null)),
            },
            new ExampleStep
            {
                Title = "H on |1>",
                Subtitle = "One Hadamard, far side of the equator",
                Explanation = "H|1> = (|0>-|1>)/sqrt(2). Arrow on -X. Columns still equal.",
                Eli5 =
                    "The previous slide was sure 1, arrow down. One Hadamard moved it onto the equator, on the opposite side from the red cap. The blue and pink columns are the same height. M now returns 0 or 1 with equal chance. That is new. Sure 1 was certain. The minus sign is why the arrow is opposite the red cap rather than on it. Press the on-screen H button once and the arrow travels back down to sure 1. Press H again and it returns to this equator. The H key opens Help. The next slide is that down-arrow result, prepared for you.",
                HoldSeconds = 14f,
                OnEnter = () => SetLive(("H|1>", Qubit.One.Apply(Hadamard.Instance), "H")),
            },
            new ExampleStep
            {
                Title = "H then H on |1>",
                Subtitle = "The path returns to sure 1",
                Explanation = "The second H undoes the first. Arrow down, same as sure 1.",
                Eli5 =
                    "This picture is sure 1 again, arrow down, pink column full. It looks like the sure-1 slide because two Hadamards undo each other. The previous slide was the halfway point: arrow on the equator, opposite the red cap, columns equal. Press the on-screen H button to go back to that halfway arrow. Press H again and the arrow comes down. You are not stuck. The gate undoes itself.",
                HoldSeconds = 16f,
                OnEnter = () => SetLive(("H H|1>", Qubit.One.Apply(Hadamard.Instance).Apply(Hadamard.Instance), null)),
            },
            new ExampleStep
            {
                Title = "Pauli-X on |0>",
                Subtitle = "Quantum NOT",
                Explanation = "X swaps the two amplitudes. Sure 0 and sure 1 trade places.",
                Eli5 =
                    "This picture is already after X: sure 1, arrow down, pink column full. Press X and the arrow travels up to sure 0. Press X again and it comes back down. On a sure 0 or a sure 1, that swap is the whole effect. On a later slide the arrow points along the red cap and the columns are equal. X leaves that arrow where it is. The button is not broken.",
                HoldSeconds = 14f,
                OnEnter = () => SetLive(("after X", Qubit.Zero.Apply(PauliX.Instance), "X")),
            },
            new ExampleStep
            {
                Title = "2) Hadamard |0>",
                Subtitle = "Equal superposition",
                Explanation = "H|0> = (|0>+|1>)/sqrt(2). Bloch vector on +X. Born: P(0)=P(1)=1/2.",
                Eli5 =
                    "Hadamard turns sure 0 into a fair mix of 0 and 1. The arrow lies on the red cap, on the equator. The blue and pink columns are the same height. P0 and P1 are both one half, so M returns 0 or 1 with equal chance. P(+) on the panel is 1 because the arrow points along the red cap. That is a different question. M does not ask it. Both chances are really in the state. Nothing is hiding a finished 0 or 1 until you press M. The numbers by the label are many practice draws. They should come out near half and half. The Shots button rolls them again and does not collapse the arrow. Reload starts you on this equator. Press the on-screen H button once and the arrow goes straight up to sure 0. Press H again and you return here. The H key opens Help. Drag phi to walk the arrow around the equator. The columns stay equal. Phi does nothing when the arrow is straight up or straight down.",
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
                    "Both pictures are here so you can see the change. Left, labeled before: the arrow is on the equator and the columns are equal. That mix is still live. Right, labeled after: one finished draw. The arrow is down and only the pink column remains. This saved draw is always 1, so Reload will not show a 0. Shift+Tab to the left wire and press M to collapse that mix yourself. The arrow goes straight up or straight down, and it will not always be 1. The right wire stays the saved example.",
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
                    "The arrow sits partway between straight up and the equator. The blue column is three times the pink one: chance of 0 is 3/4, chance of 1 is 1/4. A single press of M can still return 1. The numbers by the label count many fresh draws of this same state. More of them should be 0. The Shots button rolls that count again. The arrow on the sphere does not collapse when you do.",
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
                    "Both arrows are fair mixes. The blue and pink columns match, and P0 is one half on both, so M is fifty-fifty either way. Look at P(+) on the panel. It is 1 for the arrow on the red cap and 0 for the arrow on the opposite side. That is the measurement phase does change. Shift+Tab picks a wire. Drag phi and that arrow walks around the equator. The other arrow stays put. The columns stay equal the whole way.",
                HoldSeconds = 16f,
                OnEnter = () => SetLive(("|+>", Qubit.Plus, null), ("|->", Qubit.Minus, null)),
            },
            new ExampleStep
            {
                Title = "Interference",
                Subtitle = "H on |+> and H on |->",
                Recipe = ["H"],
                Explanation = "Left lands on sure 0. Right lands on sure 1. Faded columns are the mix before H.",
                Eli5 =
                    "Both sides started as fair mixes, same column heights, arrows on opposite sides of the equator. Hadamard sent them to opposite poles. Left: the arrow is now straight up, sure 0. Right: the arrow is now straight down, sure 1. The faint columns are the fifty-fifty chances from before the gate. The solid column is the sure result after it. The side the arrow started on is the whole difference.",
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
                    "X does not move an arrow that already lies on the red cap. Z does. This picture is already the result: the arrow is opposite the red cap, and the columns are still equal height. Press Z and the arrow travels back to the red cap. Press Z again and it returns to this side. The columns never change height. Z flips the side. It does not flip the chances.",
                HoldSeconds = 14f,
                OnEnter = () => SetLive(("Z|+>", Qubit.Plus.Apply(PauliZ.Instance), "Z")),
            },
            new ExampleStep
            {
                Title = "Pauli-Y on |0>",
                Subtitle = "An imaginary amplitude",
                Explanation = "Y|0> = i|1>. The arrow is still sure 1. i on the only amplitude is global phase.",
                Eli5 =
                    "Y on sure 0 ends at sure 1. The arrow points straight down, the pink column is full, and this picture matches the sure-1 slide. It does not point along the green axis. The pink ring is turned, and that turn is the extra factor. With only one column showing, a turn of its ring does not move the arrow. The green axis needs a fair mix, with both columns present. That is the next slide.",
                HoldSeconds = 16f,
                OnEnter = () => SetLive(("Y|0>", Qubit.Zero.Apply(PauliY.Instance), "Y")),
            },
            new ExampleStep
            {
                Title = "|+i>",
                Subtitle = "The green axis",
                Explanation = "(|0> + i|1>) / sqrt(2). Columns equal. The beta ring is at a right angle.",
                Eli5 =
                    "This is another fair mix. The columns are equal, so M is still fifty-fifty. The arrow is not on the red cap. It lies on the green axis: toward you, or away from you, depending on the camera. The ring over the pink column sits a quarter turn away from the ring over the blue column. Phase here is a place on the sphere, not only a minus sign on the red axis. Drag phi to walk off this axis. The columns stay equal.",
                HoldSeconds = 16f,
                OnEnter = () => SetLive(("|+i>", Qubit.PlusI, null)),
            },
            new ExampleStep
            {
                Title = "Global phase",
                Subtitle = "Both amplitudes times i",
                Explanation = "The rings turn together. The arrow and the columns do not move.",
                Eli5 =
                    "The arrow is still on the red cap. The columns are still equal. Both rings have turned by a quarter turn together. Press Phase and both rings turn again. The arrow does not move, and the columns do not change. A turn that hits both rings the same way is not a new state. A turn that hits only one ring is. That second kind is what moved the arrow on the earlier slides.",
                HoldSeconds = 16f,
                OnEnter = () => SetLive(("i|+>", Qubit.Plus.WithGlobalPhase(new Complex(0, 1)), null)),
            },
            new ExampleStep
            {
                Title = "Joint chances",
                Subtitle = "Four bars for a product",
                Explanation = "q0 is H|0>, q1 is |1>. Bars: P(00)=0, P(01)=1/2, P(10)=0, P(11)=1/2.",
                Eli5 =
                    "Each sphere is still its own state. q0, the first wire, is a fair mix. q1, the second wire, is sure 1. The four bars are the chances for the pair, written as first wire then second wire. 00 and 10 are zero, because the second wire is never 0. 01 and 11 are each one half. The bars multiply: fair chance on the first wire, times a sure 1 on the second. Press CX to entangle them. CX uses the selected wire as the control and flips the other wire where the control is 1. The bars change, and they will not match the next slide. The next slide is a new pair, prepared as 00 or 11.",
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
                Recipe = ["H", "CX"],
                Explanation = "Bars are 1/2, 0, 0, 1/2. The dot is the missing arrow. The numbers are many pair draws.",
                Eli5 =
                    "Each wire is a dot at the center of its sphere. That dot is the missing arrow: equal columns, and no direction of its own. The numbers on the four bars count many draws of both bits together. 00 and 11 take almost all of them. 01 and 10 stay near zero. One press of M is a single agreeing pair, and both dots shoot to the same pole. Shots on one wire only would show half and half, and would hide that the bits match.",
                HoldSeconds = 18f,
                OnEnter = () => SetBell(),
            },
            new ExampleStep
            {
                Title = "The copy that fails",
                Subtitle = "CNOT copies a sure bit, not an unknown mix",
                Recipe = ["CX"],
                Explanation = "Left: sure 1 copied onto sure 1. Right: the fair mix and the target become a Bell pair.",
                Eli5 =
                    "The left pair started as sure 1 and sure 0. CNOT copied the bit, so both arrows point down. The right pair started as the red-cap mix and sure 0. The same gate does not make a second arrow. It makes the four bars of a Bell pair, and each wire is a dot at the center. A sure bit can be copied. An unknown qubit cannot.",
                HoldSeconds = 18f,
                OnEnter = () =>
                {
                    SetLive(
                        ("copy", Qubit.One, "CX"),
                        ("target", Qubit.One, null),
                        ("mix", Qubit.Zero, "CX"),
                        ("blank", Qubit.Zero, null));
                    _spanStart = 2;
                    _vector = StateVector.FromProduct(Qubit.Plus, Qubit.Zero);
                    Cnot.Apply(_vector, 0, 1);
                    SyncFromVector();
                    TallyPairs(200);
                },
            },
            new ExampleStep
            {
                Title = "Quarter turn",
                Subtitle = "S walks the red cap onto the green axis",
                Recipe = ["S"],
                Explanation = "S|1> = i|1>. On the fair mix the columns stay equal and the arrow leaves the red cap.",
                Eli5 =
                    "This arrow started on the red cap, a fair mix of 0 and 1. One S turns it onto the green axis. The columns stay the same height. Press S again and the arrow reaches the opposite side of the equator, which is what Z does in one step. |+i> is this gate's result, not a finished state with no gate behind it.",
                HoldSeconds = 16f,
                OnEnter = () => SetLive(("S|+>", Qubit.Plus.Apply(PhaseS.Instance), "S")),
            },
            new ExampleStep
            {
                Title = "Red-axis answers",
                Subtitle = "Ask both wires the P(+) question",
                Recipe = ["H", "CX", "H"],
                Explanation = "H on both, then M. The answers still agree. A shared classical bit cannot fake this.",
                Eli5 =
                    "Computational M on the Bell pair can be faked by a shared classical bit that is already 0 or already 1. This slide asks a different question: the red-axis question, P(+). Hadamard on both wires turns that question into ordinary M, and the answers still match. Press Red to roll it again. Agreement on this axis is the part a shared bit cannot copy.",
                HoldSeconds = 18f,
                OnEnter = () =>
                {
                    SetBell();
                    AskRedAxis();
                },
            },
            new ExampleStep
            {
                Title = "Teleportation",
                Subtitle = "The message lands on Bob",
                Recipe = ["H", "CX", "M", "XZ"],
                Explanation = "Message and Alice are measured. Bob receives X, Z, both, or neither.",
                Eli5 =
                    "Three wires. The first two start as a Bell pair. The third is a state you set with theta and phi. Measure the message and Alice's wire, then apply X, Z, both, or neither on Bob from those two bits. Bob's arrow matches the message. Drag the sliders and the protocol runs again. The badge on Bob names the correction.",
                HoldSeconds = 18f,
                OnEnter = () => RunTeleport(Math.PI / 2, 0),
            },
        ];
    }
}
