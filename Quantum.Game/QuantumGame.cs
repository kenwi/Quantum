using System.Numerics;
using Quantum.Circuit;
using Quantum.Demos;
using Quantum.Gates;
using Quantum.Render;
using Quantum.State;
using Rayforge;
using Raylib_cs;

namespace Quantum;

/// <summary>
/// Rayforge desktop game that visualizes Quantum examples in 3D.
/// Geometry comes from simulator amplitudes (Bloch vectors + Born columns).
/// Tour can auto-play or be stepped manually; amplitudes are editable live.
/// </summary>
public sealed class QuantumGame : GameBase
{
    private readonly ExampleTour _tour = new();
    private readonly StateVisualizer _visualizer = new();
    private readonly UiCanvas _ui = new();
    private readonly ControlPanel _controls = new();
    private readonly CircuitGrid _circuit = new();
    private readonly CircuitPanel _circuitPanel;
    private readonly ScrollPopup _popup = new();
    private float _screenshotTimer = -1f;
    private bool _quitAfterScreenshot;
    private string? _screenshotPath;
    private float _uiScaleToast;

    public QuantumGame()
    {
        _circuitPanel = new CircuitPanel(_circuit);
    }

    protected override void OnInitialize()
    {
        _ui.Ensure();
        UiType.Load();
        Context.Log.Info(
            $"Quantum ready - UI design {UiCanvas.DesignWidth}x{UiCanvas.DesignHeight}, " +
            "manual tour + live Bloch edits.");

        string? circuitMode = Environment.GetEnvironmentVariable("QUANTUM_CIRCUIT");
        if (circuitMode is "bell" or "open" or "placed" or "live" or "measure" or "amps")
        {
            _circuit.Enter(_tour);
            if (circuitMode == "placed")
            {
                _circuit.PlaceSample();
            }
            else if (circuitMode == "live")
            {
                _circuit.PlaceLive();
            }
            else if (circuitMode == "measure")
            {
                _circuit.PlaceMeasure();
            }
            else if (circuitMode == "amps")
            {
                _circuit.PlaceAmpSpan();
            }

            if (string.Equals(Environment.GetEnvironmentVariable("QUANTUM_HIDE_GRID"), "1", StringComparison.Ordinal) &&
                _circuit.GridShown)
            {
                _circuit.ToggleGrid();
            }
        }

        if (int.TryParse(Environment.GetEnvironmentVariable("QUANTUM_START_STEP"), out int step) &&
            step >= 0)
        {
            _tour.JumpTo(step);
        }

        if (float.TryParse(
                Environment.GetEnvironmentVariable("QUANTUM_MOTION"),
                System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture,
                out float motion))
        {
            _tour.FreezeMotion(PauliX.Instance, motion);
        }

        string? popup = Environment.GetEnvironmentVariable("QUANTUM_POPUP");
        if (!string.IsNullOrWhiteSpace(popup))
        {
            if (popup.Equals("help", StringComparison.OrdinalIgnoreCase) ||
                popup.Equals("h", StringComparison.OrdinalIgnoreCase))
            {
                _tour.SetHelp(true);
            }
            else if (popup.Equals("eli5", StringComparison.OrdinalIgnoreCase) ||
                     popup.Equals("i", StringComparison.OrdinalIgnoreCase))
            {
                _tour.SetEli5(true);
            }
        }

        string? path = Environment.GetEnvironmentVariable("QUANTUM_SCREENSHOT");
        if (!string.IsNullOrWhiteSpace(path))
        {
            _screenshotPath = path;
            _screenshotTimer = 1.25f;
            if (float.TryParse(
                    Environment.GetEnvironmentVariable("QUANTUM_SCREENSHOT_DELAY"),
                    System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture,
                    out float delay) &&
                delay > 0f)
            {
                _screenshotTimer = delay;
            }

            _quitAfterScreenshot =
                string.Equals(
                    Environment.GetEnvironmentVariable("QUANTUM_AUTO_QUIT"),
                    "1",
                    StringComparison.Ordinal);
        }

        string? forceHover = Environment.GetEnvironmentVariable("QUANTUM_FORCE_HOVER");
        if (!string.IsNullOrWhiteSpace(forceHover))
        {
            _visualizer.ForceHoverKind = forceHover;
        }

        if (float.TryParse(
                Environment.GetEnvironmentVariable("QUANTUM_UI_ZOOM"),
                System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture,
                out float zoom))
        {
            _ui.SetZoom(zoom);
            Context.Log.Info($"UI content zoom forced to {_ui.Zoom:0.00}");
        }

        // Screenshot / QUANTUM_FULLSCREEN should already be exclusive fullscreen from Program.cs.
        // If the WM ignored the flag, force it so media still covers the monitor.
        bool wantFullscreen =
            !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("QUANTUM_SCREENSHOT")) ||
            string.Equals(Environment.GetEnvironmentVariable("QUANTUM_FULLSCREEN"), "1", StringComparison.OrdinalIgnoreCase);
        if (wantFullscreen && !Raylib.IsWindowFullscreen())
        {
            Raylib.ToggleFullscreen();
            Context.Log.Info(
                $"Forced fullscreen for capture ({Raylib.GetScreenWidth()}x{Raylib.GetScreenHeight()})");
        }
    }

    public override void Update(float deltaTime)
    {
        // The web canvas already maps CSS pointer pixels into the framebuffer.
        // An extra scale on top of that shifts hit-testing away from the pointer.
        if (Context.IsBrowser)
        {
            Raylib.SetMouseScale(1f, 1f);
            Raylib.SetMouseOffset(0, 0);
        }

        Vector2 uiMouse = _ui.ScreenToUi(Raylib.GetMousePosition());
        SceneState early = _tour.BuildScene();
        _popup.Update(_tour, early, uiMouse);
        if (early.ShowHud && !_popup.WantsMouse && !early.ShowEli5 && !early.ShowHelp)
        {
            if (_circuit.Open)
            {
                _circuitPanel.Update(uiMouse, deltaTime);
            }
            else
            {
                _controls.Update(_tour, _circuit, uiMouse, deltaTime);
            }
        }

        // Enter hides the circuit grid. T hides the top bar and the footer. A text field keeps both keys.
        if (_circuit.Open && !TextField.Focused)
        {
            if (Raylib.IsKeyPressed(KeyboardKey.Enter) || Raylib.IsKeyPressed(KeyboardKey.KpEnter))
            {
                _circuit.ToggleGrid();
            }

            if (Raylib.IsKeyPressed(KeyboardKey.T))
            {
                _circuit.ToggleChrome();
            }
        }

        if (Raylib.IsKeyPressed(KeyboardKey.Escape))
        {
            if (_tour.PopupOpen)
            {
                _tour.SetEli5(false);
                _tour.SetHelp(false);
                return;
            }

            Context.Runtime.RequestQuit();
            return;
        }

        // While a popup is open or HUD is hidden, skip tour/edit hotkeys that would steal focus.
        // I / H / F / scroll keys are handled by ScrollPopup (F still works with HUD off).
        if (_tour.ShowHud && !_tour.PopupOpen && !_circuit.Open)
        {
            HandleTourKeys();
            HandleEditKeys();
        }

        if (_tour.ShowHud && !_tour.PopupOpen)
        {
            HandleUiZoomKeys();
        }

        if (Raylib.IsKeyPressed(KeyboardKey.S) && !_visualizer.Flying)
        {
            CaptureScreenshot(DefaultScreenshotPath());
        }

        if (_uiScaleToast > 0f)
        {
            _uiScaleToast = Math.Max(0f, _uiScaleToast - deltaTime);
        }

        _tour.Update(deltaTime);
        _visualizer.Update(deltaTime, PresentScene());

        if (_screenshotTimer >= 0f)
        {
            _screenshotTimer -= deltaTime;
            if (_screenshotTimer <= 0f && _screenshotPath is not null)
            {
                CaptureScreenshot(_screenshotPath);
                _screenshotTimer = -1f;
                if (_quitAfterScreenshot)
                {
                    Context.Runtime.RequestQuit();
                }
            }
        }
    }

    public override void Draw()
    {
        if (Context.IsBrowser)
        {
            Raylib.SetMouseScale(1f, 1f);
            Raylib.SetMouseOffset(0, 0);
        }

        SceneState scene = PresentScene();
        Vector2 uiMouse = _ui.ScreenToUi(Raylib.GetMousePosition());

        Raylib.BeginDrawing();
        Raylib.ClearBackground(Palette.Background);

        _visualizer.Draw(scene);

        if (scene.ShowHud)
        {
            _ui.Begin();
            Hud.Draw(
                scene,
                (float)Context.Diagnostics.Fps,
                _visualizer.Hover,
                uiMouse,
                _controls,
                _circuitPanel,
                _popup,
                _ui.Zoom,
                _uiScaleToast,
                _visualizer.KetAnchors,
                _visualizer.CameraModeName);
            _ui.EndAndBlit();
        }
        else
        {
            // Tiny restore hint so clean 3D mode is never a trap.
            const string hint = "F show UI";
            int size = 18;
            int tw = UiType.Width(hint, size);
            Raylib.DrawRectangle(12, 12, tw + 16, 28, new Color(0, 0, 0, 120));
            UiType.Draw(hint, 20, 18, size, new Color(200, 210, 230, 220));
        }

        Raylib.EndDrawing();
    }

    public override void Dispose()
    {
        _ui.Dispose();
    }

    private SceneState PresentScene()
    {
        SceneState tourScene = _tour.BuildScene();
        return _circuit.Open ? _circuit.BuildScene(tourScene) : tourScene;
    }

    private void HandleTourKeys()
    {
        if (Raylib.IsKeyPressed(KeyboardKey.Space))
        {
            _tour.TogglePause();
        }

        if (Raylib.IsKeyPressed(KeyboardKey.N) ||
            Raylib.IsKeyPressed(KeyboardKey.RightBracket) ||
            Raylib.IsKeyPressed(KeyboardKey.PageUp))
        {
            _tour.Next();
        }

        if (Raylib.IsKeyPressed(KeyboardKey.PageDown))
        {
            _tour.Previous();
        }

        if (Raylib.IsKeyPressed(KeyboardKey.P) ||
            Raylib.IsKeyPressed(KeyboardKey.LeftBracket))
        {
            // Avoid fighting with Ctrl/Cmd+P if any host binds it.
            if (!Raylib.IsKeyDown(KeyboardKey.LeftControl) && !Raylib.IsKeyDown(KeyboardKey.RightControl))
            {
                _tour.Previous();
            }
        }

        if (Raylib.IsKeyPressed(KeyboardKey.R))
        {
            _tour.Reset();
        }

        if (Raylib.IsKeyPressed(KeyboardKey.U))
        {
            _tour.ReloadStep();
        }

        // Jump to example 1..9 (0 -> 10th if present). Skip when Ctrl is held (UI zoom reset).
        bool ctrl = Raylib.IsKeyDown(KeyboardKey.LeftControl) || Raylib.IsKeyDown(KeyboardKey.RightControl);
        if (!ctrl)
        {
            for (int digit = 0; digit <= 9; digit++)
            {
                KeyboardKey key = KeyboardKey.Zero + digit;
                if (!Raylib.IsKeyPressed(key))
                {
                    continue;
                }

                int target = digit == 0 ? 9 : digit - 1;
                if (target < _tour.Count)
                {
                    _tour.JumpTo(target);
                }
            }
        }
    }

    private void HandleUiZoomKeys()
    {
        bool plus =
            Raylib.IsKeyPressed(KeyboardKey.Equal) ||
            Raylib.IsKeyPressed(KeyboardKey.KpAdd);
        bool minus =
            Raylib.IsKeyPressed(KeyboardKey.Minus) ||
            Raylib.IsKeyPressed(KeyboardKey.KpSubtract);
        bool reset =
            Raylib.IsKeyPressed(KeyboardKey.Zero) &&
            (Raylib.IsKeyDown(KeyboardKey.LeftControl) || Raylib.IsKeyDown(KeyboardKey.RightControl));

        if (plus && _ui.AdjustZoom(UiCanvas.ZoomStep))
        {
            _uiScaleToast = 1.6f;
            Context.Log.Info($"UI content zoom {_ui.Zoom:0.00} (stretch min {_ui.FitScale:0.00})");
        }
        else if (minus && _ui.AdjustZoom(-UiCanvas.ZoomStep))
        {
            _uiScaleToast = 1.6f;
            Context.Log.Info($"UI content zoom {_ui.Zoom:0.00} (stretch min {_ui.FitScale:0.00})");
        }
        else if (reset)
        {
            _ui.ResetZoom();
            _uiScaleToast = 1.6f;
            Context.Log.Info("UI zoom reset to 1.00");
        }
    }

    private void HandleEditKeys()
    {
        if (Raylib.IsKeyPressed(KeyboardKey.Tab) &&
            (Raylib.IsKeyDown(KeyboardKey.LeftShift) || Raylib.IsKeyDown(KeyboardKey.RightShift)))
        {
            _tour.CycleQubit(1);
        }

        const double thetaStep = 0.06;
        const double phiStep = 0.08;

        if (Raylib.IsKeyDown(KeyboardKey.Q))
        {
            _tour.NudgeTheta(-thetaStep * Raylib.GetFrameTime() * 60.0);
        }

        if (Raylib.IsKeyDown(KeyboardKey.E))
        {
            _tour.NudgeTheta(thetaStep * Raylib.GetFrameTime() * 60.0);
        }

        if (!_visualizer.Flying && Raylib.IsKeyDown(KeyboardKey.A))
        {
            _tour.NudgePhi(-phiStep * Raylib.GetFrameTime() * 60.0);
        }

        if (!_visualizer.Flying && Raylib.IsKeyDown(KeyboardKey.D))
        {
            _tour.NudgePhi(phiStep * Raylib.GetFrameTime() * 60.0);
        }

        if (Raylib.IsKeyPressed(KeyboardKey.X))
        {
            _tour.ApplyGate(PauliX.Instance);
        }

        if (Raylib.IsKeyPressed(KeyboardKey.Y))
        {
            _tour.ApplyGate(PauliY.Instance);
        }

        if (Raylib.IsKeyPressed(KeyboardKey.Z))
        {
            _tour.ApplyGate(PauliZ.Instance);
        }

        // H opens Help (ScrollPopup). Hadamard is the panel H button only.

        if (Raylib.IsKeyPressed(KeyboardKey.M))
        {
            _tour.MeasureActive();
        }

        if (Raylib.IsKeyPressed(KeyboardKey.B))
        {
            _tour.MeasureMany();
        }

        if (Raylib.IsKeyPressed(KeyboardKey.G))
        {
            _tour.ApplyGlobalPhase();
        }

        if (Raylib.IsKeyPressed(KeyboardKey.C))
        {
            _tour.ApplyCnot();
        }
    }

    private void CaptureScreenshot(string path)
    {
        try
        {
            string? dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            // LoadImageFromScreen reads the GL backbuffer at the real window size.
            // TakeScreenshot on this host often grabbed the wrong region/size.
            Image image = Raylib.LoadImageFromScreen();
            try
            {
                if (!Raylib.ExportImage(image, path))
                {
                    Context.Log.Warn($"Screenshot export failed: {path}");
                    return;
                }

                Context.Log.Info(
                    $"Screenshot written: {path} ({image.Width}x{image.Height})");
            }
            finally
            {
                Raylib.UnloadImage(image);
            }
        }
        catch (Exception ex)
        {
            Context.Log.Warn($"Screenshot failed: {ex.Message}");
        }
    }

    private static string DefaultScreenshotPath()
    {
        string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            "Work",
            "Quantum",
            $"quantum-{stamp}.png");
    }
}
