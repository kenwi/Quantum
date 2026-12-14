using System.Numerics;
using Raylib_cs;

namespace Quantum.Render;

/// <summary>
/// HUD surface that is always blitted over the entire window (stretch, no inset).
/// +/- changes how large the UI looks by changing the design resolution that is stretched:
/// a smaller design surface stretched to the full window makes widgets larger, and a larger
/// design surface makes them smaller. Widgets stay anchored to the design edges, so the
/// blit never letterboxes or shrinks into the center.
/// </summary>
public sealed class UiCanvas : IDisposable
{
    public const int BaseWidth = 1024;
    public const int BaseHeight = 576;

    public const float MinZoom = 0.45f;
    public const float MaxZoom = 2.00f;
    public const float ZoomStep = 0.10f;

    /// <summary>Startup size. Below 1 so the HUD is smaller on a full monitor; +/- still scales it.</summary>
    public const float DefaultZoom = 0.65f;

    /// <summary>Current layout width in design pixels. HUD code reads this while drawing.</summary>
    public static int DesignWidth { get; private set; } = BaseWidth;

    /// <summary>Current layout height in design pixels.</summary>
    public static int DesignHeight { get; private set; } = BaseHeight;

    private RenderTexture2D _target;
    private bool _ready;
    private int _textureWidth = BaseWidth;
    private int _textureHeight = BaseHeight;
    private float _zoom = DefaultZoom;

    /// <summary>User content scale (1 = base 1024x576 stretched to the window). Default is <see cref="DefaultZoom"/>.</summary>
    public float Zoom => _zoom;

    /// <summary>How many window pixels one design pixel covers on the shorter axis.</summary>
    public float FitScale { get; private set; } = 1f;

    /// <summary>Same as <see cref="FitScale"/>: the blit already includes content scale.</summary>
    public float Scale => FitScale;

    /// <summary>Blit origin is the window origin.</summary>
    public Vector2 Offset => Vector2.Zero;

    public void Ensure()
    {
        ApplyDesignSize();
        if (_ready && _textureWidth == DesignWidth && _textureHeight == DesignHeight)
        {
            return;
        }

        if (_ready)
        {
            Raylib.UnloadRenderTexture(_target);
            _ready = false;
        }

        _target = Raylib.LoadRenderTexture(DesignWidth, DesignHeight);
        Raylib.SetTextureFilter(_target.Texture, TextureFilter.Bilinear);
        _textureWidth = DesignWidth;
        _textureHeight = DesignHeight;
        _ready = true;
    }

    /// <summary>
    /// Nudge content scale by <paramref name="delta"/> (typically +/- <see cref="ZoomStep"/>).
    /// Returns true when the clamped value changed.
    /// </summary>
    public bool AdjustZoom(float delta)
    {
        float next = Math.Clamp(_zoom + delta, MinZoom, MaxZoom);
        next = MathF.Round(next * 100f) / 100f;
        next = Math.Clamp(next, MinZoom, MaxZoom);
        if (MathF.Abs(next - _zoom) < 0.001f)
        {
            return false;
        }

        _zoom = next;
        ApplyDesignSize();
        return true;
    }

    public void ResetZoom() => SetZoom(DefaultZoom);

    /// <summary>Set an absolute content scale, clamped to <see cref="MinZoom"/>..<see cref="MaxZoom"/>.</summary>
    public void SetZoom(float zoom)
    {
        _zoom = Math.Clamp(MathF.Round(zoom * 100f) / 100f, MinZoom, MaxZoom);
        ApplyDesignSize();
    }

    public void Begin()
    {
        Ensure();
        UpdateFit();
        Raylib.BeginTextureMode(_target);
        Raylib.ClearBackground(new Color(0, 0, 0, 0));
    }

    public void EndAndBlit()
    {
        Raylib.EndTextureMode();

        int screenW = Math.Max(1, Raylib.GetScreenWidth());
        int screenH = Math.Max(1, Raylib.GetScreenHeight());

        // OpenGL render textures are stored upside-down; negative source height flips them.
        // Destination is the full window. Zoom never changes this rectangle.
        var source = new Rectangle(0, 0, _target.Texture.Width, -_target.Texture.Height);
        var dest = new Rectangle(0, 0, screenW, screenH);
        Raylib.DrawTexturePro(_target.Texture, source, dest, Vector2.Zero, 0f, Color.White);
    }

    /// <summary>Map window mouse pixels into the current design resolution.</summary>
    public Vector2 ScreenToUi(Vector2 screen)
    {
        UpdateFit();
        int screenW = Math.Max(1, Raylib.GetScreenWidth());
        int screenH = Math.Max(1, Raylib.GetScreenHeight());
        return new Vector2(
            screen.X / screenW * DesignWidth,
            screen.Y / screenH * DesignHeight);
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

    private void ApplyDesignSize()
    {
        // Higher zoom -> fewer design pixels stretched across the same window -> larger widgets.
        float z = Math.Clamp(_zoom, MinZoom, MaxZoom);
        int width = Math.Clamp((int)MathF.Round(BaseWidth / z), 320, 4096);
        int height = Math.Clamp((int)MathF.Round(BaseHeight / z), 180, 4096);
        DesignWidth = width;
        DesignHeight = height;
    }

    private void UpdateFit()
    {
        int screenW = Math.Max(1, Raylib.GetScreenWidth());
        int screenH = Math.Max(1, Raylib.GetScreenHeight());
        FitScale = MathF.Min(screenW / (float)DesignWidth, screenH / (float)DesignHeight);
    }
}
