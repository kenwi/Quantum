using System.Numerics;
using Quantum.Circuit;
using Quantum.Demos;
using Quantum.Gates;
using Quantum.State;
using Raylib_cs;

namespace Quantum.Render;

/// <summary>
/// Educational tweak panel: Bloch theta/phi sliders + gate buttons.
/// Uses design-resolution UI coordinates (see <see cref="UiCanvas"/>).
/// </summary>
internal sealed class ControlPanel
{
    private enum DragKind
    {
        None,
        Theta,
        Phi,
    }

    private DragKind _drag;
    private bool _dense;
    private Rectangle _thetaTrack;
    private Rectangle _phiTrack;
    private Rectangle _btnX;
    private Rectangle _btnY;
    private Rectangle _btnZ;
    private Rectangle _btnH;
    private Rectangle _btnS;
    private Rectangle _btnM;
    private Rectangle _btnRed;
    private Rectangle _btnShots;
    private Rectangle _btnPhase;
    private Rectangle _btnCnot;
    private Rectangle _btnReload;
    private Rectangle _btnPrev;
    private Rectangle _btnNext;
    private Rectangle _btnPause;
    private Rectangle _btnCircuit;
    private Vector2 _uiMouse;
    private const float TipDelay = 0.5f;
    private string? _hoverKey;
    private float _hoverTime;
    private bool _tipHidden;
    private string? _tip;
    private Rectangle _tipAnchor;

    public bool WantsMouse { get; private set; }

    public void Update(ExampleTour tour, CircuitGrid circuit, Vector2 uiMouse, float deltaTime)
    {
        _uiMouse = uiMouse;
        WantsMouse = false;
        Layout(UiFrame.Measure(tour.LiveCount));

        bool down = Raylib.IsMouseButtonDown(MouseButton.Left);
        bool pressed = Raylib.IsMouseButtonPressed(MouseButton.Left);
        TrackTip(tour, uiMouse, deltaTime, pressed);
        bool released = Raylib.IsMouseButtonReleased(MouseButton.Left);

        if (released)
        {
            _drag = DragKind.None;
        }

        if (_drag == DragKind.Theta && down)
        {
            WantsMouse = true;
            float t = SliderValue(uiMouse.X, _thetaTrack);
            tour.GetActiveBloch(out _, out double phi);
            tour.SetActiveBloch(t * Math.PI, phi);
            return;
        }

        if (_drag == DragKind.Phi && down)
        {
            WantsMouse = true;
            tour.GetActiveBloch(out double theta, out _, out bool phiDefined);
            if (!phiDefined)
            {
                return;
            }

            float t = SliderValue(uiMouse.X, _phiTrack);
            tour.SetActiveBloch(theta, t * Math.Tau - Math.PI);
            return;
        }

        if (!pressed)
        {
            return;
        }

        if (Contains(_thetaTrack, uiMouse))
        {
            _drag = DragKind.Theta;
            WantsMouse = true;
            float t = SliderValue(uiMouse.X, _thetaTrack);
            tour.GetActiveBloch(out _, out double phi);
            tour.SetActiveBloch(t * Math.PI, phi);
            return;
        }

        if (Contains(_phiTrack, uiMouse))
        {
            _drag = DragKind.Phi;
            WantsMouse = true;
            tour.GetActiveBloch(out double theta, out _, out bool phiDefined);
            if (!phiDefined)
            {
                return;
            }

            float t = SliderValue(uiMouse.X, _phiTrack);
            tour.SetActiveBloch(theta, t * Math.Tau - Math.PI);
            return;
        }

        if (Contains(_btnPrev, uiMouse))
        {
            WantsMouse = true;
            tour.Previous();
            return;
        }

        if (Contains(_btnCircuit, uiMouse))
        {
            WantsMouse = true;
            circuit.Enter(tour);
            return;
        }

        if (Contains(_btnNext, uiMouse))
        {
            WantsMouse = true;
            tour.Next();
            return;
        }

        if (Contains(_btnPause, uiMouse))
        {
            WantsMouse = true;
            tour.TogglePause();
            return;
        }

        if (Contains(_btnX, uiMouse))
        {
            WantsMouse = true;
            tour.ApplyGate(PauliX.Instance);
            return;
        }

        if (Contains(_btnY, uiMouse))
        {
            WantsMouse = true;
            tour.ApplyGate(PauliY.Instance);
            return;
        }

        if (Contains(_btnZ, uiMouse))
        {
            WantsMouse = true;
            tour.ApplyGate(PauliZ.Instance);
            return;
        }

        if (Contains(_btnH, uiMouse))
        {
            WantsMouse = true;
            tour.ApplyGate(Hadamard.Instance);
            return;
        }

        if (Contains(_btnS, uiMouse))
        {
            WantsMouse = true;
            tour.ApplyGate(PhaseS.Instance);
            return;
        }

        if (Contains(_btnShots, uiMouse))
        {
            WantsMouse = true;
            tour.MeasureMany();
            return;
        }

        if (Contains(_btnPhase, uiMouse))
        {
            WantsMouse = true;
            tour.ApplyGlobalPhase();
            return;
        }

        if (Contains(_btnRed, uiMouse))
        {
            WantsMouse = true;
            tour.AskRedAxis();
            return;
        }

        if (Contains(_btnCnot, uiMouse))
        {
            WantsMouse = true;
            tour.ApplyCnot();
            return;
        }

        if (Contains(_btnM, uiMouse))
        {
            WantsMouse = true;
            tour.MeasureActive();
            return;
        }

        if (Contains(_btnReload, uiMouse))
        {
            WantsMouse = true;
            tour.ReloadStep();
        }
    }

    public void Draw(SceneState scene)
    {
        UiFrame.Metrics frame = UiFrame.Measure(scene.Qubits.Count);
        Layout(frame);
        Rectangle panel = frame.Tweak;
        int x = (int)panel.X;
        int y = (int)panel.Y;
        int panelW = (int)panel.Width;
        bool compact = _dense || panel.Height < 200;
        int titleSize = compact ? 16 : 20;
        int bodySize = compact ? 13 : 16;

        Raylib.DrawRectangleRec(panel, Palette.Panel);
        Raylib.DrawRectangleLines(x, y, panelW, (int)panel.Height, Palette.Grid);
        UiType.Draw("Tweak state", x + 12, y + 6, titleSize, Palette.Accent);

        string active = scene.Qubits.Count == 0
            ? "no qubit"
            : scene.Qubits[Math.Clamp(scene.ActiveQubit, 0, scene.Qubits.Count - 1)].Label;
        string mode = scene.Paused ? "Manual" : "Auto";
        if (scene.Edited)
        {
            mode += ", edited";
        }

        mode += $"  {active}";
        if (!compact)
        {
            UiType.Draw(
                UiFrame.Fit(mode, bodySize, panelW - 24, UiFace.Regular),
                x + 12,
                y + 6 + titleSize + 2,
                bodySize,
                scene.Paused ? Palette.State : Palette.Body,
                UiFace.Regular);
        }

        DrawButton(_btnPrev, "Prev");
        DrawButton(_btnPause, scene.Paused ? "Play" : "Pause");
        DrawButton(_btnNext, "Next");
        DrawButton(_btnCircuit, "Circuit");

        double p0 = Math.Cos(scene.Theta * 0.5);
        p0 *= p0;
        DrawSlider(
            _thetaTrack,
            "theta",
            (float)(scene.Theta / Math.PI),
            $"{scene.Theta:0.00}   P(0) {p0:0.000}");

        string phiValue = scene.PhiDefined
            ? $"{scene.Phi:0.00}   0 = +X"
            : "unused at the poles";
        DrawSlider(
            _phiTrack,
            "phi",
            scene.PhiDefined ? (float)((scene.Phi + Math.PI) / Math.Tau) : 0.5f,
            phiValue);

        DrawButton(_btnX, "X");
        DrawButton(_btnY, "Y");
        DrawButton(_btnZ, "Z");
        DrawButton(_btnH, "H");
        DrawButton(_btnS, "S");
        DrawButton(_btnM, "M");
        DrawButton(_btnShots, "Shots");
        DrawButton(_btnPhase, "Phase");
        DrawButton(_btnCnot, "CX");
        DrawButton(_btnRed, "Red");
        DrawButton(_btnReload, "Reload");
        DrawTip(frame);
    }

    private void TrackTip(ExampleTour tour, Vector2 uiMouse, float deltaTime, bool pressed)
    {
        (string Key, Rectangle Rect, string Text)? hit = HoveredButton(tour, uiMouse);
        if (hit is null)
        {
            _hoverKey = null;
            _hoverTime = 0f;
            _tip = null;
            _tipHidden = false;
            return;
        }

        if (hit.Value.Key != _hoverKey)
        {
            _hoverKey = hit.Value.Key;
            _hoverTime = 0f;
            _tip = null;
            _tipHidden = false;
        }

        _tipAnchor = hit.Value.Rect;
        if (pressed)
        {
            _tip = null;
            _tipHidden = true;
            return;
        }

        if (_tipHidden)
        {
            return;
        }

        _hoverTime += deltaTime;
        if (_hoverTime >= TipDelay)
        {
            _tip = hit.Value.Text;
        }
    }

    private (string Key, Rectangle Rect, string Text)? HoveredButton(ExampleTour tour, Vector2 uiMouse)
    {
        (string Key, Rectangle Rect, string Text)[] buttons =
        [
            ("prev", _btnPrev, "Previous lesson. The tour stays paused."),
            ("pause", _btnPause, tour.Paused
                ? "Resume auto-advance."
                : "Pause auto-advance. The scene stays until you step."),
            ("next", _btnNext, "Next lesson. The tour stays paused."),
            ("circuit", _btnCircuit, "Open the grid. Drag H, X, CX, a sphere, Live, On/Off, or Amps onto a cell. +row and +col grow it. -row and -col shrink it."),
            ("x", _btnX, "Pauli-X. Sure 0 and sure 1 trade places. An arrow on the red cap stays."),
            ("y", _btnY, "Pauli-Y. Sure 0 ends at sure 1. The ring turns. The arrow does not go green."),
            ("z", _btnZ, "Pauli-Z. The arrow flips to the other side. Column heights stay."),
            ("h", _btnH, "Hadamard on the selected wire. The H key opens Help, not this gate."),
            ("s", _btnS, "Quarter turn around Z. On a fair mix the arrow walks onto the green axis."),
            ("red", _btnRed, "Ask both wires the red-axis question. On a Bell pair the answers agree."),
            ("m", _btnM, "Measure the selected wire. A mix becomes sure 0 or sure 1."),
            ("shots", _btnShots, "Count many draws of this state. The arrow does not collapse."),
            ("phase", _btnPhase, "Turn both rings by the same amount. The arrow stays put."),
            ("cx", _btnCnot, "CNOT. The selected wire is the control and flips the other when it is 1."),
            ("reload", _btnReload, "Restore this lesson and drop your edits."),
        ];

        foreach ((string key, Rectangle rect, string text) in buttons)
        {
            if (Contains(rect, uiMouse))
            {
                return (key, rect, text);
            }
        }

        return null;
    }

    private void DrawTip(UiFrame.Metrics frame)
    {
        if (string.IsNullOrEmpty(_tip))
        {
            return;
        }

        const int size = 15;
        const int pad = 10;
        int maxText = Math.Min(460, Math.Max(160, (int)frame.Tweak.Width - pad * 2));
        List<string> lines = UiType.Wrap(_tip, size, maxText, UiFace.Regular);
        if (lines.Count > 3)
        {
            lines = lines.GetRange(0, 3);
        }

        int boxW = maxText + pad * 2;
        int boxH = pad * 2 + lines.Count * (size + 4);
        int rightLimit = (int)frame.Live.X - 12;
        int x = (int)_tipAnchor.X;
        if (x + boxW > rightLimit)
        {
            x = Math.Max(8, rightLimit - boxW);
        }

        int y = (int)_tipAnchor.Y - boxH - 8;
        int top = (int)frame.Top + 8;
        int footerTop = frame.Height - frame.Bottom;
        if (y < top)
        {
            y = (int)_tipAnchor.Y + (int)_tipAnchor.Height + 8;
        }

        if (y + boxH > footerTop - 6)
        {
            y = Math.Max(top, footerTop - 6 - boxH);
        }

        Raylib.DrawRectangle(x, y, boxW, boxH, Palette.Tooltip);
        Raylib.DrawRectangleLines(x, y, boxW, boxH, Palette.Accent);
        int lineY = y + pad;
        foreach (string line in lines)
        {
            UiType.Draw(line, x + pad, lineY, size, Palette.Body, UiFace.Regular);
            lineY += size + 4;
        }
    }

    private void Layout(UiFrame.Metrics frame)
    {
        Rectangle panel = frame.Tweak;
        int x = (int)panel.X + 12;
        int w = (int)panel.Width - 24;
        _dense = panel.Height < 176;
        bool compact = _dense || panel.Height < 210;
        int titleSize = compact ? 16 : 20;
        int bodySize = compact ? 13 : 16;
        int btnH = compact ? 20 : 26;
        int gap = 6;

        // Dense panels keep the wire name on the title row, so the buttons start sooner.
        int y = (int)panel.Y + 6 + titleSize + (compact ? 6 : 2 + bodySize + 6);
        int btnW = (w - gap * 3) / 4;
        _btnPrev = new Rectangle(x, y, btnW, btnH);
        _btnPause = new Rectangle(x + (btnW + gap), y, btnW, btnH);
        _btnNext = new Rectangle(x + (btnW + gap) * 2, y, btnW, btnH);
        _btnCircuit = new Rectangle(x + (btnW + gap) * 3, y, w - (btnW + gap) * 3, btnH);

        int trackH = compact ? 8 : 12;
        int labelSize = compact ? 12 : 15;
        int sliderStep = labelSize + 2 + trackH + (compact ? 6 : 10);
        int thetaTrackY = (int)_btnPrev.Y + btnH + labelSize + 6;
        int phiTrackY = thetaTrackY + sliderStep;
        int gateY = phiTrackY + trackH + (compact ? 6 : 12);
        int panelBottom = (int)panel.Y + (int)panel.Height - 6;
        if (gateY + btnH > panelBottom)
        {
            int minStep = labelSize + 2 + trackH + 2;
            thetaTrackY = (int)_btnPrev.Y + btnH + labelSize + 4;
            phiTrackY = thetaTrackY + minStep;
            gateY = phiTrackY + trackH + 4;
            if (gateY + btnH > panelBottom)
            {
                gateY = Math.Max(phiTrackY + trackH + 4, panelBottom - btnH);
            }
        }

        _thetaTrack = new Rectangle(x, thetaTrackY, w, trackH);
        _phiTrack = new Rectangle(x, phiTrackY, w, trackH);

        int gateGap = 4;
        int row2Y = gateY + btnH + 4;
        int panelBottomLimit = (int)panel.Y + (int)panel.Height - 6;
        if (row2Y + btnH > panelBottomLimit)
        {
            row2Y = panelBottomLimit - btnH;
            if (row2Y < gateY + btnH)
            {
                gateY = Math.Max((int)_phiTrack.Y + (int)_phiTrack.Height + 4, row2Y - btnH - 4);
            }
        }

        int cell = (w - gateGap * 4) / 5;
        _btnX = new Rectangle(x, gateY, cell, btnH);
        _btnY = new Rectangle(x + (cell + gateGap), gateY, cell, btnH);
        _btnZ = new Rectangle(x + (cell + gateGap) * 2, gateY, cell, btnH);
        _btnH = new Rectangle(x + (cell + gateGap) * 3, gateY, cell, btnH);
        _btnS = new Rectangle(x + (cell + gateGap) * 4, gateY, w - (cell + gateGap) * 4, btnH);

        int cell2 = (w - gateGap * 5) / 6;
        _btnM = new Rectangle(x, row2Y, cell2, btnH);
        _btnShots = new Rectangle(x + (cell2 + gateGap), row2Y, cell2, btnH);
        _btnPhase = new Rectangle(x + (cell2 + gateGap) * 2, row2Y, cell2, btnH);
        _btnCnot = new Rectangle(x + (cell2 + gateGap) * 3, row2Y, cell2, btnH);
        _btnRed = new Rectangle(x + (cell2 + gateGap) * 4, row2Y, cell2, btnH);
        _btnReload = new Rectangle(x + (cell2 + gateGap) * 5, row2Y, w - (cell2 + gateGap) * 5, btnH);
    }

    private static void DrawSlider(Rectangle track, string label, float t01, string value)
    {
        t01 = Math.Clamp(t01, 0f, 1f);
        int labelSize = track.Height < 12 ? 12 : 15;
        int labelY = (int)track.Y - labelSize - 2;
        int labelWidth = UiType.Width(label, labelSize);
        int valueMax = Math.Max(24, (int)track.Width - labelWidth - 12);
        string fitted = UiFrame.Fit(value, labelSize, valueMax);
        int valueWidth = UiType.Width(fitted, labelSize);
        UiType.Draw(label, (int)track.X, labelY, labelSize, Palette.Body);
        UiType.Draw(fitted, (int)(track.X + track.Width - valueWidth), labelY, labelSize, Palette.Dim);
        Raylib.DrawRectangleRec(track, new Color(40, 46, 60, 255));
        float knobX = track.X + t01 * track.Width;
        Raylib.DrawRectangle((int)track.X, (int)track.Y, (int)(t01 * track.Width), (int)track.Height, Palette.Amp0);
        Raylib.DrawCircle((int)knobX, (int)(track.Y + track.Height * 0.5f), track.Height < 12 ? 6f : 8f, Palette.StateGlow);
    }

    private void DrawButton(Rectangle rect, string label)
    {
        bool hot = Contains(rect, _uiMouse);
        Raylib.DrawRectangleRec(rect, hot ? new Color(48, 58, 78, 255) : new Color(32, 40, 56, 255));
        Raylib.DrawRectangleLinesEx(rect, 1, Palette.Accent);
        int size = rect.Width < 78 ? 14 : 18;
        int tw = UiType.Width(label, size);
        UiType.Draw(
            label,
            (int)(rect.X + (rect.Width - tw) * 0.5f),
            (int)(rect.Y + Math.Max(2, (rect.Height - size) * 0.5f)),
            size,
            Palette.Title);
    }

    private static bool Contains(Rectangle rect, Vector2 p) =>
        p.X >= rect.X && p.X <= rect.X + rect.Width &&
        p.Y >= rect.Y && p.Y <= rect.Y + rect.Height;

    private static float SliderValue(float mouseX, Rectangle track) =>
        Math.Clamp((mouseX - track.X) / Math.Max(track.Width, 1f), 0f, 1f);
}
