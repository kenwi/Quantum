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

        _live[_active] = gate.Apply(_live[_active]);
        if (_active < _badges.Count)
        {
            _badges[_active] = gate switch
            {
                PauliX => "X",
                Hadamard => "H",
                _ => null,
            };
        }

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
        if (_active < _badges.Count)
        {
            _badges[_active] = "M";
        }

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
                GateBadge = i < _badges.Count ? _badges[i] : null,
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

    private void SetLive(params (string Label, Qubit Bit, string? Badge)[] qubits)
    {
        _live.Clear();
        _labels.Clear();
        _badges.Clear();
        foreach ((string label, Qubit bit, string? badge) in qubits)
        {
            _labels.Add(label);
            _live.Add(bit.Clone());
            _badges.Add(badge);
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
                Subtitle = "The sure 0 state",
                Explanation = "alpha=1, beta=0. Arrow straight up (called +Z). P(0)=1.",
                Eli5 =
                    "A qubit can be a sure 0 or a sure 1, like a bit that is definitely 0 or definitely 1. " +
                    "Here it is sure 0. The arrow on the sphere points straight up. The arrow stays on the surface.\n\n" +
                    "If you measure now, you always get 0. The tall blue column is that certainty.\n\n" +
                    "Drag the theta slider from the left (arrow up, sure 0) toward the right (arrow down, sure 1).",
                HoldSeconds = 3.0f,
                OnEnter = () => SetLive(("q0", Qubit.Zero, null)),
            },
            new ExampleStep
            {
                Title = "Basis |1>",
                Subtitle = "The sure 1 state",
                Explanation = "alpha=0, beta=1. Arrow straight down. P(1)=1.",
                Eli5 =
                    "Same idea, now sure 1. The arrow points straight down. Measure and you always get 1.",
                HoldSeconds = 3.0f,
                OnEnter = () => SetLive(("q0", Qubit.One, null)),
            },
            new ExampleStep
            {
                Title = "1) Pauli-X on |0>",
                Subtitle = "Quantum NOT",
                Explanation = "X swaps the two amplitudes. Sure 0 and sure 1 trade places.",
                Eli5 =
                    "This picture is already the result: sure 1, arrow down. Press the X button and the arrow goes up to sure 0. " +
                    "Press X again and it comes back down. That swap is the whole effect on a sure 0 or a sure 1. " +
                    "On the fifty-fifty state that points along the red axis, X leaves the arrow where it is.",
                HoldSeconds = 3.6f,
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
                HoldSeconds = 4.0f,
                OnEnter = () => SetLive(("H|0>", Qubit.Zero.Apply(Hadamard.Instance), "H")),
            },
            new ExampleStep
            {
                Title = "2) Measurement",
                Subtitle = "Born rule collapse",
                Explanation = "Frozen draw: result 1, arrow down. Before that, both chances were 1/2.",
                Eli5 =
                    "This slide already did the measurement, and this frozen draw came out 1. The mix is gone. " +
                    "The arrow is down, and only the pink column is left. That snap is collapse. " +
                    "Before the snap the two columns were equal, so 0 and 1 each had chance one half. " +
                    "The chance is the square of the size of each amplitude, which is why the columns read 0.5 when the printed amplitudes look like 0.707. " +
                    "Reload repeats this same draw of 1. To roll for yourself, go back to the Hadamard slide and press M there.",
                HoldSeconds = 4.2f,
                OnEnter = () =>
                {
                    var bit = Qubit.Zero.Apply(Hadamard.Instance);
                    bit.Measure(new Random(42));
                    SetLive(("after measure", bit, "M"));
                    _outcomeNote = "This run measured 1. The state is now sure 1. Seed 42 only means Reload will draw 1 again.";
                },
            },
            new ExampleStep
            {
                Title = "3) H then H on |1>",
                Subtitle = "Hadamard is its own inverse",
                Explanation = "Back at sure 1. One H reaches the far equator (next slide).",
                Eli5 =
                    "Doing Hadamard twice puts the state back. This picture is that return: sure 1, arrow down, same as the sure-1 slide. " +
                    "The middle step is next: one Hadamard on sure 1 points the arrow to the far side of the equator, still fifty-fifty. " +
                    "Press H once here to see that middle. Press H again and the arrow comes back down.",
                HoldSeconds = 4.0f,
                OnEnter = () => SetLive(("H H|1>", Qubit.One.Apply(Hadamard.Instance).Apply(Hadamard.Instance), null)),
            },
            new ExampleStep
            {
                Title = "3) Mid-step |->",
                Subtitle = "After one H on |1>",
                Explanation = "H|1> = (|0>-|1>)/sqrt(2). Bloch vector on -X. Relative phase matters.",
                Eli5 =
                    "Still fifty-fifty, same column heights as the mix that points the other way. " +
                    "The new part is a minus sign, called a phase. You do not see it in the columns. " +
                    "You see it as the arrow sitting on the opposite side of the equator. " +
                    "Press H here and you land on sure 1. Press H on the mix that points along the red axis and you land on sure 0.",
                HoldSeconds = 3.6f,
                OnEnter = () => SetLive(("H|1>", Qubit.One.Apply(Hadamard.Instance), "H")),
            },
            new ExampleStep
            {
                Title = "4) Two-qubit register",
                Subtitle = "Product state (no entanglement yet)",
                Explanation = "q[0] is a fair mix. q[1] is sure 1. Tab picks which one you edit.",
                Eli5 =
                    "Two separate qubits. The one labeled q[0] is a fair mix: equal columns, arrow on the equator. " +
                    "The one labeled q[1] is sure 1: arrow down, pink column only. " +
                    "Tab picks which label the sliders and buttons edit. Editing one does not change the other. " +
                    "They are not tangled together.",
                HoldSeconds = 4.5f,
                OnEnter = () => SetLive(
                    ("q[0]", Qubit.Zero.Apply(Hadamard.Instance), "H"),
                    ("q[1]", Qubit.Zero.Apply(PauliX.Instance), "X")),
            },
            new ExampleStep
            {
                Title = "4) Measure register",
                Subtitle = "Independent Born draws",
                Explanation = "MeasureAll collapses each product-state wire. Edit or re-measure with M.",
                Eli5 =
                    "q[0] was a fair mix, so its bit can be 0 or 1. q[1] was already sure 1, so its bit is 1 every time. " +
                    "This frozen run shows the pair 0, 1. Reload repeats that pair. The wires still do not affect each other. " +
                    "Entanglement, where measuring one changes the other, is not in this register. " +
                    "To roll q[0] again: Tab to q[0], press H to rebuild the mix, then press M.",
                HoldSeconds = 4.5f,
                OnEnter = () =>
                {
                    var q0 = Qubit.Zero.Apply(Hadamard.Instance);
                    var q1 = Qubit.Zero.Apply(PauliX.Instance);
                    var rng = new Random(7);
                    int b0 = q0.Measure(rng);
                    int b1 = q1.Measure(rng);
                    SetLive(("q[0]", q0, null), ("q[1]", q1, null));
                    _outcomeNote = $"This run measured {b0} then {b1}. Seed 7 only means Reload repeats that pair.";
                },
            },
            new ExampleStep
            {
                Title = "|+> and |->",
                Subtitle = "Phase on the equator",
                Explanation = "Same chances. One arrow on red +X, the other on the opposite side.",
                Eli5 =
                    "Two fair mixes that look identical if you only watch the probability columns. " +
                    "The difference is phase: one arrow on +X (|+>), one on -X (|->). " +
                    "Tab selects which sphere you edit. Drag phi and that arrow walks around the equator. " +
                    "The columns stay equal the whole way. The other sphere stays put until you Tab to it.",
                HoldSeconds = 4.0f,
                OnEnter = () => SetLive(("|+>", Qubit.Plus, null), ("|->", Qubit.Minus, null)),
            },
        ];
    }
}
