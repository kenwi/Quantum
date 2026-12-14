using System.Numerics;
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
    private Rectangle _thetaTrack;
    private Rectangle _phiTrack;
    private Rectangle _btnX;
    private Rectangle _btnH;
    private Rectangle _btnM;
    private Rectangle _btnReload;
    private Rectangle _btnPrev;
    private Rectangle _btnNext;
    private Rectangle _btnPause;
    private Vector2 _uiMouse;

    public bool WantsMouse { get; private set; }

    public void Update(ExampleTour tour, Vector2 uiMouse)
    {
        _uiMouse = uiMouse;
        WantsMouse = false;
        Layout();

        bool down = Raylib.IsMouseButtonDown(MouseButton.Left);
        bool pressed = Raylib.IsMouseButtonPressed(MouseButton.Left);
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

        if (Contains(_btnH, uiMouse))
        {
            WantsMouse = true;
            tour.ApplyGate(Hadamard.Instance);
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
        Layout();
        const int panelW = 340;
        const int panelH = 250;
        int x = 20;
        int y = UiCanvas.DesignHeight - 110 - panelH - 8;

        Raylib.DrawRectangle(x, y, panelW, panelH, Palette.Panel);
        Raylib.DrawRectangleLines(x, y, panelW, panelH, Palette.Grid);
        Raylib.DrawText("Tweak state", x + 14, y + 10, 22, Palette.Accent);

        string mode = scene.Paused ? "PAUSED - manual" : "AUTO play";
        if (scene.Edited)
        {
            mode += " (edited)";
        }

        Raylib.DrawText(mode, x + 14, y + 36, 18, scene.Paused ? Palette.State : Palette.Body);

        DrawButton(_btnPrev, "< Prev");
        DrawButton(_btnPause, scene.Paused ? "Play" : "Pause");
        DrawButton(_btnNext, "Next >");

        string active = scene.Qubits.Count == 0
            ? "no qubit"
            : $"editing {scene.Qubits[Math.Clamp(scene.ActiveQubit, 0, scene.Qubits.Count - 1)].Label}";
        Raylib.DrawText(active, x + 14, y + 88, 18, Palette.Title);

        double p0 = Math.Cos(scene.Theta * 0.5);
        p0 *= p0;
        DrawSlider(
            _thetaTrack,
            "theta (polar)  0=|0> .. pi=|1>",
            (float)(scene.Theta / Math.PI),
            $"theta={scene.Theta:0.00}  P(0)~{p0:0.000}");

        string phiValue = scene.PhiDefined
            ? $"phi={scene.Phi:0.00}  (0 = red axis, track ends = opposite side)"
            : "phi has no effect straight up or down";
        DrawSlider(
            _phiTrack,
            "phi: spin the arrow around the equator (no effect straight up or down)",
            scene.PhiDefined ? (float)((scene.Phi + Math.PI) / Math.Tau) : 0.5f,
            phiValue);

        DrawButton(_btnX, "X");
        DrawButton(_btnH, "H");
        DrawButton(_btnM, "M");
        DrawButton(_btnReload, "Reload");

        Raylib.DrawText(
            "Tab wire  Q/E theta  A/D phi  X/M keys  H btn gate",
            x + 14,
            y + panelH - 22,
            14,
            Palette.Dim);
    }

    private void Layout()
    {
        const int panelW = 340;
        int x = 20;
        int y = UiCanvas.DesignHeight - 110 - 250 - 8;

        _btnPrev = new Rectangle(x + 14, y + 58, 90, 26);
        _btnPause = new Rectangle(x + 114, y + 58, 100, 26);
        _btnNext = new Rectangle(x + 224, y + 58, 100, 26);

        _thetaTrack = new Rectangle(x + 14, y + 130, panelW - 28, 14);
        _phiTrack = new Rectangle(x + 14, y + 178, panelW - 28, 14);

        _btnX = new Rectangle(x + 14, y + 204, 50, 26);
        _btnH = new Rectangle(x + 72, y + 204, 50, 26);
        _btnM = new Rectangle(x + 130, y + 204, 50, 26);
        _btnReload = new Rectangle(x + 190, y + 204, 134, 26);
    }

    private static void DrawSlider(Rectangle track, string label, float t01, string value)
    {
        t01 = Math.Clamp(t01, 0f, 1f);
        Raylib.DrawText(label, (int)track.X, (int)track.Y - 18, 16, Palette.Body);
        Raylib.DrawRectangleRec(track, new Color(40, 46, 60, 255));
        float knobX = track.X + t01 * track.Width;
        Raylib.DrawRectangle((int)track.X, (int)track.Y, (int)(t01 * track.Width), (int)track.Height, Palette.Amp0);
        Raylib.DrawCircle((int)knobX, (int)(track.Y + track.Height * 0.5f), 9f, Palette.StateGlow);
        Raylib.DrawText(value, (int)track.X, (int)(track.Y + track.Height + 2), 14, Palette.Dim);
    }

    private void DrawButton(Rectangle rect, string label)
    {
        bool hot = Contains(rect, _uiMouse);
        Raylib.DrawRectangleRec(rect, hot ? new Color(48, 58, 78, 255) : new Color(32, 40, 56, 255));
        Raylib.DrawRectangleLinesEx(rect, 1, Palette.Accent);
        int tw = Raylib.MeasureText(label, 18);
        Raylib.DrawText(
            label,
            (int)(rect.X + (rect.Width - tw) * 0.5f),
            (int)(rect.Y + 4),
            18,
            Palette.Title);
    }

    private static bool Contains(Rectangle rect, Vector2 p) =>
        p.X >= rect.X && p.X <= rect.X + rect.Width &&
        p.Y >= rect.Y && p.Y <= rect.Y + rect.Height;

    private static float SliderValue(float mouseX, Rectangle track) =>
        Math.Clamp((mouseX - track.X) / Math.Max(track.Width, 1f), 0f, 1f);
}
