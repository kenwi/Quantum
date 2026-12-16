using System.Numerics;
using Quantum.Demos;
using Quantum.State;
using Raylib_cs;

namespace Quantum.Render;

/// <summary>
/// Shared scrollable modal for ELI5 ("I") and Help ("H"). Wheel and keys scroll when content overflows.
/// Also owns the Help / i / HUD chrome chips.
/// </summary>
internal sealed class ScrollPopup
{
    private const int Pad = 18;
    private const int TitleSize = 26;
    private const int BodySize = 20;
    private const int LineGap = 6;
    private const int FooterSize = 16;
    private const float WheelStep = 36f;
    private const float KeyStep = 28f;
    private const float PageFrac = 0.85f;

    private static readonly string HelpBody =
        "Tour\n" +
        "  SPACE / Pause button   Toggle AUTO vs PAUSED\n" +
        "  N / ], Page Up, Next   Next example (stays paused)\n" +
        "  P / [, Page Down, Prev   Previous example (stays paused)\n" +
        "  1-9   Jump to example (paused)\n" +
        "  R   Reset to first example\n" +
        "  U / Reload   Restore current example (drop edits)\n" +
        "\n" +
        "Explainers\n" +
        "  I / i chip   Plain-language popup for this example\n" +
        "  H / Help chip   This hotkey list\n" +
        "  Wheel, Up/Down, J/K, Home/End   Scroll popup\n" +
        "  Page Up / Page Down   Scroll while this popup is open. Closed, Page Up is next and Page Down is previous\n" +
        "  Esc   Close popup (or quit if none open)\n" +
        "\n" +
        "Live edits\n" +
        "  Theta / phi sliders   Set Bloch angles; 3D updates live\n" +
        "  Q / E   Nudge theta    A / D   Nudge phi\n" +
        "  Shift+Tab   Select register wire\n" +
        "  X / Y / Z keys   Pauli gates on the selected wire (arrow travels on the sphere)\n" +
        "  M   Measure selected wire\n" +
        "  B   Measure many copies and tally 0s and 1s (live state stays)\n" +
        "  G   Global phase times i (rings turn, arrow stays)\n" +
        "  C   CNOT from the selected wire to the other (two-qubit vector)\n" +
        "  H gate button   Hadamard (keyboard H opens Help)\n" +
        "  S gate button   Quarter turn around Z (keyboard S saves a screenshot)\n" +
        "  Red button   Red-axis question on both wires of an entangled pair\n" +
        "  Circuit button   Empty grid. Drag H, X, CX, a sphere, Live, On/Off, or Amps. Each row picks a start. +row and +col grow it. -row and -col shrink it\n" +
        "  Enter   Hide or show the circuit grid. A focused text field keeps the key\n" +
        "  T   Hide the top bar and the footer so the toolbox sits on the bottom edge. T again restores them\n" +
        "\n" +
        "UI and camera\n" +
        "  F / HUD chip   Hide or show 2D HUD + hover tips (clean 3D)\n" +
        "  + / -   Scale UI content (45%-200%; texture still fills the window)    Ctrl+0   Reset to 65%\n" +
        "  Tab   Switch Orbit and Flying. The name shows beside the subtitle\n" +
        "  Orbit   Arrows look. Shift+Up closer, Shift+Down farther. O toggles auto-orbit\n" +
        "  Flying   WASD moves. Arrows rotate. Pitch stays where you set it\n" +
        "  Hover 3D parts   Educational tips (when HUD is on)\n" +
        "  Hover a tweak button   A short note after a moment. A click hides it\n" +
        "  S   Screenshot";

    private Rectangle _box;
    private Rectangle _btnClose;
    private Rectangle _btnHelp;
    private Rectangle _btnInfo;
    private Rectangle _btnHud;
    private float _scroll;
    private int _contentHeight;
    private int _viewHeight;
    private Vector2 _uiMouse;
    private int _lastExample = -1;
    private PopupKind _lastKind = PopupKind.None;

    private enum PopupKind
    {
        None,
        Eli5,
        Help,
    }

    public bool WantsMouse { get; private set; }

    public void Update(ExampleTour tour, SceneState scene, Vector2 uiMouse)
    {
        _uiMouse = uiMouse;
        WantsMouse = false;
        LayoutChrome(UiFrame.Measure(Math.Max(1, tour.LiveCount)));

        if (scene.ExampleIndex != _lastExample)
        {
            _lastExample = scene.ExampleIndex;
            if (tour.ShowEli5)
            {
                _scroll = 0f;
            }
        }

        PopupKind kind = KindOf(scene);
        if (kind != _lastKind)
        {
            _lastKind = kind;
            _scroll = 0f;
        }

        // F / HUD chip always available (also when HUD is hidden via screen-space handling in QuantumGame).
        if (Raylib.IsKeyPressed(KeyboardKey.F))
        {
            tour.ToggleHud();
            return;
        }

        if (scene.ShowHud && Raylib.IsMouseButtonPressed(MouseButton.Left) && Contains(_btnHud, uiMouse))
        {
            WantsMouse = true;
            tour.ToggleHud();
            return;
        }

        if (Raylib.IsKeyPressed(KeyboardKey.I))
        {
            tour.ToggleEli5();
            if (tour.ShowEli5)
            {
                _scroll = 0f;
            }
        }

        if (Raylib.IsKeyPressed(KeyboardKey.H))
        {
            tour.ToggleHelp();
            if (tour.ShowHelp)
            {
                _scroll = 0f;
            }
        }

        // After I/H, tour may have restored HUD while `scene` is still the pre-toggle snapshot.
        if (!tour.ShowHud)
        {
            return;
        }

        bool pressed = Raylib.IsMouseButtonPressed(MouseButton.Left);
        if (pressed && Contains(_btnInfo, uiMouse))
        {
            WantsMouse = true;
            tour.ToggleEli5();
            if (tour.ShowEli5)
            {
                _scroll = 0f;
            }

            return;
        }

        if (pressed && Contains(_btnHelp, uiMouse))
        {
            WantsMouse = true;
            tour.ToggleHelp();
            if (tour.ShowHelp)
            {
                _scroll = 0f;
            }

            return;
        }

        if (!scene.ShowEli5 && !scene.ShowHelp)
        {
            return;
        }

        LayoutBox(UiFrame.Measure(Math.Max(1, tour.LiveCount)));
        RebuildMetrics(scene);

        if (pressed && Contains(_btnClose, uiMouse))
        {
            WantsMouse = true;
            Close(tour);
            return;
        }

        if (pressed && !Contains(_box, uiMouse) &&
            !Contains(_btnInfo, uiMouse) &&
            !Contains(_btnHelp, uiMouse) &&
            !Contains(_btnHud, uiMouse))
        {
            WantsMouse = true;
            Close(tour);
            return;
        }

        if (Contains(_box, uiMouse))
        {
            WantsMouse = true;
            float wheel = Raylib.GetMouseWheelMove();
            if (MathF.Abs(wheel) > 0.01f)
            {
                _scroll -= wheel * WheelStep;
                ClampScroll();
            }
        }

        // Escape is handled by QuantumGame so one keypress does not also quit.

        float page = _viewHeight * PageFrac;
        if (Raylib.IsKeyDown(KeyboardKey.Down) || Raylib.IsKeyDown(KeyboardKey.J))
        {
            _scroll += KeyStep;
            ClampScroll();
        }

        if (Raylib.IsKeyDown(KeyboardKey.Up) || Raylib.IsKeyDown(KeyboardKey.K))
        {
            _scroll -= KeyStep;
            ClampScroll();
        }

        if (Raylib.IsKeyPressed(KeyboardKey.PageDown))
        {
            _scroll += page;
            ClampScroll();
        }

        if (Raylib.IsKeyPressed(KeyboardKey.PageUp))
        {
            _scroll -= page;
            ClampScroll();
        }

        if (Raylib.IsKeyPressed(KeyboardKey.Home))
        {
            _scroll = 0f;
        }

        if (Raylib.IsKeyPressed(KeyboardKey.End))
        {
            _scroll = MaxScroll();
        }
    }

    public void Draw(SceneState scene)
    {
        if (!scene.ShowHud)
        {
            return;
        }

        UiFrame.Metrics frame = UiFrame.Measure(scene.Qubits.Count);
        LayoutChrome(frame);
        DrawChip(_btnHelp, scene.ShowHelp ? "Help" : "Help", scene.ShowHelp);
        DrawChip(_btnInfo, scene.ShowEli5 ? "i" : "i", scene.ShowEli5);
        DrawChip(_btnHud, "HUD", true);

        if (!scene.ShowEli5 && !scene.ShowHelp)
        {
            return;
        }

        LayoutBox(frame);
        RebuildMetrics(scene);

        Raylib.DrawRectangle(0, 0, UiCanvas.DesignWidth, UiCanvas.DesignHeight, new Color(0, 0, 0, 140));

        int x = (int)_box.X;
        int y = (int)_box.Y;
        int w = (int)_box.Width;
        int h = (int)_box.Height;

        Raylib.DrawRectangle(x, y, w, h, Palette.Tooltip);
        Raylib.DrawRectangleLines(x, y, w, h, Palette.Accent);
        Raylib.DrawRectangle(x, y, 6, h, Palette.State);

        int headingMax = (int)_btnClose.X - x - Pad - 8;
        string heading = scene.ShowHelp ? "Help: hotkeys and controls" : "Plain language: " + scene.Title;
        UiType.Draw(UiFrame.Fit(heading, TitleSize, headingMax), x + Pad, y + Pad, TitleSize, Palette.Title);
        string sub = scene.ShowHelp ? "Scroll if the list runs long" : scene.Subtitle;
        UiType.Draw(UiFrame.Fit(sub, 16, w - Pad * 2, UiFace.Regular), x + Pad, y + Pad + TitleSize + 4, 16, Palette.Accent, UiFace.Regular);

        bool closeHot = Contains(_btnClose, _uiMouse);
        Raylib.DrawRectangleRec(_btnClose, closeHot ? new Color(70, 40, 48, 255) : new Color(40, 32, 40, 255));
        Raylib.DrawRectangleLinesEx(_btnClose, 1, Palette.Amp1);
        UiType.Draw("X", (int)_btnClose.X + 10, (int)_btnClose.Y + 4, 18, Palette.Title);

        int headerBottom = y + Pad + TitleSize + 28;
        int footerTop = y + h - FooterSize - 28;
        const int hintGap = 16;
        _viewHeight = Math.Max(40, footerTop - headerBottom - hintGap);

        string body = scene.ShowHelp ? HelpBody : scene.Eli5;
        int textWidth = Math.Max(40, w - Pad * 2 - 18);
        Raylib.BeginScissorMode(x + Pad, headerBottom, textWidth, _viewHeight);

        List<string> lines = UiType.Wrap(body, BodySize, textWidth, UiFace.Regular);
        int lineY = headerBottom - (int)_scroll;
        int viewBottom = headerBottom + _viewHeight;
        foreach (string line in lines)
        {
            if (lineY >= headerBottom && lineY + BodySize <= viewBottom)
            {
                UiType.Draw(line, x + Pad, lineY, BodySize, Palette.Body, UiFace.Regular);
            }

            lineY += BodySize + LineGap;
        }

        Raylib.EndScissorMode();

        DrawScrollbar(x, headerBottom, w, _viewHeight);

        // Hint sits below the body with a clear gap. The cover starts at the hint, not over the last line.
        Raylib.DrawRectangle(x + 6, footerTop, w - 12, h - (footerTop - y) - 4, Palette.Tooltip);

        string closeHint = scene.ShowHelp ? "H or Esc to close" : "I or Esc to close";
        string hint = _contentHeight > _viewHeight
            ? "Wheel / Up Down / PgUp PgDn to scroll   " + closeHint
            : closeHint;
        UiType.Draw(UiFrame.Fit(hint, FooterSize, w - Pad * 2), x + Pad, footerTop, FooterSize, Palette.Dim);
    }

    private void DrawChip(Rectangle rect, string label, bool active)
    {
        bool hot = Contains(rect, _uiMouse);
        Raylib.DrawRectangleRec(rect, active || hot ? new Color(48, 58, 78, 255) : new Color(32, 40, 56, 255));
        Raylib.DrawRectangleLinesEx(rect, 1, active ? Palette.State : Palette.Accent);
        int tw = UiType.Width(label, 16);
        UiType.Draw(
            label,
            (int)(rect.X + (rect.Width - tw) * 0.5f),
            (int)(rect.Y + 6),
            16,
            Palette.Title);
    }

    private void LayoutChrome(UiFrame.Metrics frame)
    {
        _btnHelp = frame.Help;
        _btnInfo = frame.Info;
        _btnHud = frame.Hud;
    }

    private void LayoutBox(UiFrame.Metrics frame)
    {
        _box = frame.Popup;
        _btnClose = new Rectangle(_box.X + _box.Width - Pad - 28, _box.Y + Pad - 2, 28, 24);
    }

    private void RebuildMetrics(SceneState scene)
    {
        string body = scene.ShowHelp ? HelpBody : scene.Eli5;
        int textWidth = Math.Max(40, (int)_box.Width - Pad * 2 - 18);
        List<string> lines = UiType.Wrap(body, BodySize, textWidth, UiFace.Regular);
        _contentHeight = lines.Count * (BodySize + LineGap);
        int headerBottom = (int)_box.Y + Pad + TitleSize + 28;
        int footerTop = (int)_box.Y + (int)_box.Height - FooterSize - 28;
        _viewHeight = Math.Max(40, footerTop - headerBottom - 16);
        ClampScroll();
    }

    private void DrawScrollbar(int boxX, int viewTop, int boxW, int viewH)
    {
        if (_contentHeight <= viewH)
        {
            return;
        }

        int trackX = boxX + boxW - Pad - 8;
        int trackW = 6;
        Raylib.DrawRectangle(trackX, viewTop, trackW, viewH, new Color(40, 46, 60, 255));

        float ratio = viewH / (float)_contentHeight;
        int thumbH = Math.Max(24, (int)(viewH * ratio));
        float max = MaxScroll();
        float t = max <= 0f ? 0f : _scroll / max;
        int thumbY = viewTop + (int)((viewH - thumbH) * t);
        Raylib.DrawRectangle(trackX, thumbY, trackW, thumbH, Palette.Accent);
    }

    private float MaxScroll() => Math.Max(0f, _contentHeight - _viewHeight);

    private void ClampScroll() => _scroll = Math.Clamp(_scroll, 0f, MaxScroll());

    private static PopupKind KindOf(SceneState scene)
    {
        if (scene.ShowHelp)
        {
            return PopupKind.Help;
        }

        if (scene.ShowEli5)
        {
            return PopupKind.Eli5;
        }

        return PopupKind.None;
    }

    private static void Close(ExampleTour tour)
    {
        tour.SetEli5(false);
        tour.SetHelp(false);
    }

    private static bool Contains(Rectangle rect, Vector2 p) =>
        p.X >= rect.X && p.X <= rect.X + rect.Width &&
        p.Y >= rect.Y && p.Y <= rect.Y + rect.Height;

}
