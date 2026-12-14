using Quantum.Gates;
using Quantum.Qubits;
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
    private int _index;
    private float _elapsed;
    private bool _paused;
    private bool _edited;
    private bool _showEli5;
    private bool _showHelp;
    private bool _showHud = true;
    private int _active;
    private string? _outcomeNote;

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

    public void GetActiveBloch(out double theta, out double phi)
    {
        if (_live.Count == 0)
        {
            theta = 0;
            phi = 0;
            return;
        }

        _live[_active].GetBlochAngles(out theta, out phi);
    }

    public void SetActiveBloch(double theta, double phi)
    {
        if (_live.Count == 0)
        {
            return;
        }

        _live[_active] = Qubit.FromBloch(theta, phi);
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
        GetActiveBloch(out double theta, out double phi);
        SetActiveBloch(theta, phi + delta);
    }

    public void ApplyGate(IGate gate)
    {
        if (_live.Count == 0)
        {
            return;
        }

        _live[_active] = gate.Apply(_live[_active]);
        _edited = true;
        _paused = true;
        _outcomeNote = $"Applied {GateName(gate)} to {_labels[_active]}.";
    }

    public void MeasureActive()
    {
        if (_live.Count == 0)
        {
            return;
        }

        int outcome = _live[_active].Measure();
        _edited = true;
        _paused = true;
        _outcomeNote = $"Measured {_labels[_active]} -> {outcome}. State collapsed to |{outcome}>.";
    }

    public void Update(float deltaTime)
    {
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
            views.Add(new QubitView
            {
                Label = i < _labels.Count ? _labels[i] : $"q[{i}]",
                Qubit = _live[i],
            });
        }

        GetActiveBloch(out double theta, out double phi);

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
            HoldProgress = HoldProgress,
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
        Current.OnEnter?.Invoke();
    }

    private void SetLive(params (string Label, Qubit Bit)[] qubits)
    {
        _live.Clear();
        _labels.Clear();
        foreach ((string label, Qubit bit) in qubits)
        {
            _labels.Add(label);
            _live.Add(bit.Clone());
        }

        _active = 0;
    }

    private static string GateName(IGate gate) => gate switch
    {
        PauliX => "Pauli-X",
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
                Subtitle = "Computational ground state",
                Explanation = "alpha=1, beta=0. Bloch vector points to +Z. P(0)=1.",
                Eli5 =
                    "Think of a coin that is definitely heads. A qubit can be |0> or |1>, like heads or tails.\n\n" +
                    "Here it is 100% |0>. On the ball (Bloch sphere), the arrow points straight up.\n\n" +
                    "If you measure now, you always get 0. The tall blue column is that certainty.\n\n" +
                    "Tip: drag the theta slider toward pi to tip the arrow down toward |1>.",
                HoldSeconds = 3.0f,
                OnEnter = () => SetLive(("q0", Qubit.Zero)),
            },
            new ExampleStep
            {
                Title = "Basis |1>",
                Subtitle = "Excited computational state",
                Explanation = "alpha=0, beta=1. Bloch vector points to -Z. P(1)=1.",
                Eli5 =
                    "Same coin idea, but now it is definitely tails (|1>). The arrow points straight down. " +
                    "Measure and you always get 1. Nothing mysterious yet - just the other sure answer.",
                HoldSeconds = 3.0f,
                OnEnter = () => SetLive(("q0", Qubit.One)),
            },
            new ExampleStep
            {
                Title = "1) Pauli-X on |0>",
                Subtitle = "Quantum NOT",
                Explanation = "X swaps alpha <-> beta, so |0> becomes |1>. Same idea as a classical bit flip.",
                Eli5 =
                    "Pauli-X is the quantum NOT. It flips |0> into |1> (and |1> into |0>), like flipping a classical bit. " +
                    "Watch the arrow jump from the top of the sphere to the bottom. " +
                    "Press X yourself in the tweak panel to flip again.",
                HoldSeconds = 3.6f,
                OnEnter = () => SetLive(("after X", Qubit.Zero.Apply(PauliX.Instance))),
            },
            new ExampleStep
            {
                Title = "2) Hadamard |0>",
                Subtitle = "Equal superposition",
                Explanation = "H|0> = (|0>+|1>)/sqrt(2). Bloch vector on +X. Born: P(0)=P(1)=1/2.",
                Eli5 =
                    "Hadamard is the 'maybe' button. From a sure |0>, it makes a fair mix of |0> and |1>.\n\n" +
                    "The arrow moves to the equator. Both probability columns are equal height - " +
                    "fifty-fifty if you measure.\n\n" +
                    "It is not that the bit is secretly 0 or 1 already in a classical way; " +
                    "the math carries both until you look.\n\n" +
                    "Try the H gate button twice after Reload: Hadamard twice brings you home. " +
                    "While the mix is live, drag phi to spin the tip around the equator without changing the column heights.",
                HoldSeconds = 4.0f,
                OnEnter = () => SetLive(("H|0>", Qubit.Zero.Apply(Hadamard.Instance))),
            },
            new ExampleStep
            {
                Title = "2) Measurement",
                Subtitle = "Born rule collapse",
                Explanation = "A measure collapses amplitudes to a basis state. Outcome is random with |alpha|^2, |beta|^2.",
                Eli5 =
                    "Measurement is asking the coin to pick an answer. While it was in a mix, each outcome had a chance " +
                    "(|amplitude|^2). After you measure, the mix is gone - the state snaps to pure |0> or |1>. " +
                    "That snap is called collapse. Press M to measure again after Reload.",
                HoldSeconds = 4.2f,
                OnEnter = () =>
                {
                    var bit = Qubit.Zero.Apply(Hadamard.Instance);
                    int outcome = bit.Measure(new Random(42));
                    SetLive(("after measure", bit));
                    _outcomeNote = $"Measured {outcome} (seed 42). State is now |{outcome}>.";
                },
            },
            new ExampleStep
            {
                Title = "3) H then H on |1>",
                Subtitle = "Hadamard is its own inverse",
                Explanation = "Start |1> -> H -> |-> -> H -> |1> again. H is Hermitian and H H = I.",
                Eli5 =
                    "Do Hadamard twice and you get back where you started. It undoes itself - like putting on " +
                    "and taking off the same pair of glasses. Starting from |1>, H then H lands on |1> again. " +
                    "That is why people say H is its own inverse.",
                HoldSeconds = 4.0f,
                OnEnter = () => SetLive(("H H|1>", Qubit.One.Apply(Hadamard.Instance).Apply(Hadamard.Instance))),
            },
            new ExampleStep
            {
                Title = "3) Mid-step |->",
                Subtitle = "After one H on |1>",
                Explanation = "H|1> = (|0>-|1>)/sqrt(2). Bloch vector on -X. Relative phase matters.",
                Eli5 =
                    "This is still a fifty-fifty mix, but with a minus sign between the pieces (a phase). " +
                    "Probabilities look the same as |+>, yet the arrow sits on the opposite side of the equator. " +
                    "Phase is a 'twist' you do not see in the column heights, but it matters when gates interfere.",
                HoldSeconds = 3.6f,
                OnEnter = () => SetLive(("H|1>", Qubit.One.Apply(Hadamard.Instance))),
            },
            new ExampleStep
            {
                Title = "4) Two-qubit register",
                Subtitle = "Product state (no entanglement yet)",
                Explanation = "q0 = H|0>, q1 = X|0>. Each wire has its own Bloch sphere. Tab selects a wire to edit.",
                Eli5 =
                    "Two qubits side by side. Right now each has its own story (a product state) - not tangled together yet. " +
                    "Left sphere is a coin in a fair mix; right sphere is a flipped bit sitting on |1>. " +
                    "Tab picks which wire the sliders and gates edit.",
                HoldSeconds = 4.5f,
                OnEnter = () => SetLive(
                    ("q[0]", Qubit.Zero.Apply(Hadamard.Instance)),
                    ("q[1]", Qubit.Zero.Apply(PauliX.Instance))),
            },
            new ExampleStep
            {
                Title = "4) Measure register",
                Subtitle = "Independent Born draws",
                Explanation = "MeasureAll collapses each product-state wire. Edit or re-measure with M.",
                Eli5 =
                    "We asked both coins for answers. Because they were independent, each collapses on its own. " +
                    "You get a pair of bits. (Entanglement would couple them so measuring one affects the other - " +
                    "that is not in this register yet.) Use Tab + M to re-measure one wire after Reload.",
                HoldSeconds = 4.5f,
                OnEnter = () =>
                {
                    var q0 = Qubit.Zero.Apply(Hadamard.Instance);
                    var q1 = Qubit.Zero.Apply(PauliX.Instance);
                    var rng = new Random(7);
                    int b0 = q0.Measure(rng);
                    int b1 = q1.Measure(rng);
                    SetLive(("q[0]", q0), ("q[1]", q1));
                    _outcomeNote = $"Measured bits: [{b0}, {b1}] (seed 7).";
                },
            },
            new ExampleStep
            {
                Title = "|+> and |->",
                Subtitle = "Phase on the equator",
                Explanation = "Same probabilities, opposite X hemispheres. Tweak phi on each wire to see phase.",
                Eli5 =
                    "Two fair mixes that look identical if you only watch the probability columns. " +
                    "The difference is phase: one arrow on +X (|+>), one on -X (|->). " +
                    "Drag the phi slider to spin that twist and watch the tip move around the equator.",
                HoldSeconds = 4.0f,
                OnEnter = () => SetLive(("|+>", Qubit.Plus), ("|->", Qubit.Minus)),
            },
        ];
    }
}
