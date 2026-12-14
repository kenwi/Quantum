using System.Numerics;
using Raylib_cs;

namespace Quantum.Render;

/// <summary>
/// Fixed design-resolution UI surface. All HUD draws into a RenderTexture, then the texture
/// is Fit-scaled to the window (Rayforge Fit idea + DoomFire DrawTexturePro blit with Y flip).
/// Users can multiply that Fit scale with +/- (clamped zoom).
/// </summary>
public sealed class UiCanvas : IDisposable
{
    // Smaller than a typical window so Fit-scale enlarges HUD text on common displays.
    public const int DesignWidth = 1024;
    public const int DesignHeight = 576;

    public const float MinZoom = 0.60f;
    public const float MaxZoom = 2.00f;
    public const float ZoomStep = 0.10f;

    private RenderTexture2D _target;
    private bool _ready;
    private float _fitScale = 1f;
    private float _scale = 1f;
    private float _zoom = 1f;
    private Vector2 _offset;

    /// <summary>User zoom multiplier applied on top of window Fit (1 = default).</summary>
    public float Zoom => _zoom;

    /// <summary>Fit scale before user zoom.</summary>
    public float FitScale => _fitScale;

    /// <summary>Effective blit scale (Fit * Zoom).</summary>
    public float Scale => _scale;

    public Vector2 Offset => _offset;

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
    /// Nudge user zoom by <paramref name="delta"/> (typically +/- <see cref="ZoomStep"/>).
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
    }

    public void EndAndBlit()
    {
        Raylib.EndTextureMode();

        // OpenGL RTs are upside-down in raylib; flip via negative source height (DoomFire pattern).
        var source = new Rectangle(0, 0, _target.Texture.Width, -_target.Texture.Height);
        var dest = new Rectangle(_offset.X, _offset.Y, DesignWidth * _scale, DesignHeight * _scale);
        Raylib.DrawTexturePro(_target.Texture, source, dest, Vector2.Zero, 0f, Color.White);
    }

    /// <summary>Map window mouse pixels into design-resolution UI coordinates.</summary>
    public Vector2 ScreenToUi(Vector2 screen)
    {
        UpdateLayout();
        if (_scale <= 0f)
        {
            return screen;
        }

        return new Vector2(
            (screen.X - _offset.X) / _scale,
            (screen.Y - _offset.Y) / _scale);
    }

    public void Dispose()
    {
        if (!_ready)
        {
            return;
        }

        Raylib.UnloadRenderTexture(_target);
        _ready = false;
    }

    private void UpdateLayout()
    {
        int screenW = Raylib.GetScreenWidth();
        int screenH = Raylib.GetScreenHeight();
        _fitScale = MathF.Min(screenW / (float)DesignWidth, screenH / (float)DesignHeight);
        _scale = _fitScale * _zoom;
        _offset = new Vector2(
            (screenW - DesignWidth * _scale) * 0.5f,
            (screenH - DesignHeight * _scale) * 0.5f);
    }
}
