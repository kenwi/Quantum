using System.Numerics;
using Raylib_cs;

namespace Quantum.Render;

/// <summary>
/// Fixed design-resolution UI surface. All HUD draws into a RenderTexture, then the texture
/// is always stretched to fill the window (no letterbox margins).
/// +/- zooms UI content inside the design RT (Camera2D around center), not the blit rect.
/// </summary>
public sealed class UiCanvas : IDisposable
{
    // Design surface; blit stretches this to the full window.
    public const int DesignWidth = 1024;
    public const int DesignHeight = 576;

    public const float MinZoom = 0.60f;
    public const float MaxZoom = 2.00f;
    public const float ZoomStep = 0.10f;

    private RenderTexture2D _target;
    private bool _ready;
    private float _scaleX = 1f;
    private float _scaleY = 1f;
    private float _zoom = 1f;
    private bool _mode2D;

    /// <summary>User content zoom (1 = default). Clamped; changed with +/-.</summary>
    public float Zoom => _zoom;

    /// <summary>Uniform reference scale (min of X/Y stretch) for logs/HUD.</summary>
    public float FitScale => MathF.Min(_scaleX, _scaleY);

    /// <summary>Effective content scale relative to design pixels after stretch (uses min axis).</summary>
    public float Scale => FitScale * _zoom;

    /// <summary>Blit always covers the window; offset is zero.</summary>
    public Vector2 Offset => Vector2.Zero;

    public void Ensure()
    {
        if (_ready)
        {
            return;
        }

        _target = Raylib.LoadRenderTexture(DesignWidth, DesignHeight);
        Raylib.SetTextureFilter(_target.Texture, TextureFilter.Bilinear);
        _ready = true;
    }

    /// <summary>
    /// Nudge user content zoom by <paramref name="delta"/> (typically +/- <see cref="ZoomStep"/>).
    /// Returns true when the clamped value changed.
    /// </summary>
    public bool AdjustZoom(float delta)
    {
        float next = Math.Clamp(_zoom + delta, MinZoom, MaxZoom);
        // Snap tiny float noise to hundredths for stable HUD text.
        next = MathF.Round(next * 100f) / 100f;
        next = Math.Clamp(next, MinZoom, MaxZoom);
        if (MathF.Abs(next - _zoom) < 0.001f)
        {
            return false;
        }

        _zoom = next;
        UpdateLayout();
        return true;
    }

    public void ResetZoom()
    {
        _zoom = 1f;
        UpdateLayout();
    }

    public void Begin()
    {
        Ensure();
        UpdateLayout();
        Raylib.BeginTextureMode(_target);
        Raylib.ClearBackground(new Color(0, 0, 0, 0));

        // Zoom content around the design center; edges clip inside the RT when zoomed in.
        var camera = new Camera2D
        {
            Target = new Vector2(DesignWidth * 0.5f, DesignHeight * 0.5f),
            Offset = new Vector2(DesignWidth * 0.5f, DesignHeight * 0.5f),
            Rotation = 0f,
            Zoom = _zoom,
        };
        Raylib.BeginMode2D(camera);
        _mode2D = true;
    }

    public void EndAndBlit()
    {
        if (_mode2D)
        {
            Raylib.EndMode2D();
            _mode2D = false;
        }

        Raylib.EndTextureMode();

        int screenW = Raylib.GetScreenWidth();
        int screenH = Raylib.GetScreenHeight();

        // OpenGL RTs are upside-down in raylib; flip via negative source height (DoomFire pattern).
        // Dest always fills the window - stretch, no letterboxing.
        var source = new Rectangle(0, 0, _target.Texture.Width, -_target.Texture.Height);
        var dest = new Rectangle(0, 0, screenW, screenH);
        Raylib.DrawTexturePro(_target.Texture, source, dest, Vector2.Zero, 0f, Color.White);
    }

    /// <summary>Map window mouse pixels into design-resolution UI coordinates (undo stretch + content zoom).</summary>
    public Vector2 ScreenToUi(Vector2 screen)
    {
        UpdateLayout();
        if (_scaleX <= 0f || _scaleY <= 0f || _zoom <= 0f)
        {
            return screen;
        }

        // Window -> design RT (non-uniform stretch).
        float designX = screen.X / _scaleX;
        float designY = screen.Y / _scaleY;

        // Undo Camera2D zoom around design center.
        float cx = DesignWidth * 0.5f;
        float cy = DesignHeight * 0.5f;
        return new Vector2(
            (designX - cx) / _zoom + cx,
            (designY - cy) / _zoom + cy);
    }

    public void Dispose()
    {
        if (!_ready)
        {
            return;
        }

        if (_mode2D)
        {
            Raylib.EndMode2D();
            _mode2D = false;
        }

        Raylib.UnloadRenderTexture(_target);
        _ready = false;
    }

    private void UpdateLayout()
    {
        int screenW = Math.Max(1, Raylib.GetScreenWidth());
        int screenH = Math.Max(1, Raylib.GetScreenHeight());
        _scaleX = screenW / (float)DesignWidth;
        _scaleY = screenH / (float)DesignHeight;
    }
}
