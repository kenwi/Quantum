using System.Numerics;
using Raylib_cs;

namespace Quantum.Render;

/// <summary>
/// Fixed design-resolution UI surface. All HUD draws into a RenderTexture, then the texture
/// is Fit-scaled to the window (Rayforge Fit idea + DoomFire DrawTexturePro blit with Y flip).
/// </summary>
public sealed class UiCanvas : IDisposable
{
    // Smaller than a typical window so Fit-scale enlarges HUD text on common displays.
    public const int DesignWidth = 1024;
    public const int DesignHeight = 576;

    private RenderTexture2D _target;
    private bool _ready;
    private float _scale = 1f;
    private Vector2 _offset;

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
        _scale = MathF.Min(screenW / (float)DesignWidth, screenH / (float)DesignHeight);
        _offset = new Vector2(
            (screenW - DesignWidth * _scale) * 0.5f,
            (screenH - DesignHeight * _scale) * 0.5f);
    }
}
