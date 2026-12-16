using System.Numerics;
using Raylib_cs;

namespace Quantum.Render;

/// <summary>Which bundled face a HUD string uses.</summary>
internal enum UiFace
{
    /// <summary>Source Sans 3 Regular. Popup body and other reading text.</summary>
    Regular,

    /// <summary>Source Sans 3 Semibold. Titles, buttons, footer, and other chrome.</summary>
    Strong,

    /// <summary>Source Code Pro Regular. Standalone kets such as |0> and |1>, at body size.</summary>
    Mono,
}

/// <summary>
/// Source Sans 3 for the HUD and Source Code Pro for ket labels.
/// Files live in Assets/fonts and are copied next to the host as assets/fonts.
/// </summary>
internal static class UiType
{
    private const float Spacing = 0.5f;
    private const int RasterSize = 96;

    private static Font _regular;
    private static Font _strong;
    private static Font _mono;
    private static bool _ready;

    public static void Load()
    {
        if (_ready)
        {
            return;
        }

        _regular = LoadFace("assets/fonts/SourceSans3-Regular.ttf");
        _strong = LoadFace("assets/fonts/SourceSans3-Semibold.ttf");
        _mono = LoadFace("assets/fonts/SourceCodePro-Regular.ttf");
        _ready = true;
    }

    public static int Width(string text, int size, UiFace face = UiFace.Strong)
    {
        if (string.IsNullOrEmpty(text))
        {
            return 0;
        }

        if (!_ready)
        {
            return Raylib.MeasureText(text, size);
        }

        return (int)MathF.Ceiling(Raylib.MeasureTextEx(FontOf(face), text, size, Spacing).X);
    }

    public static void Draw(string text, int x, int y, int size, Color color, UiFace face = UiFace.Strong)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        if (!_ready)
        {
            Raylib.DrawText(text, x, y, size, color);
            return;
        }

        Raylib.DrawTextEx(FontOf(face), text, new Vector2(x, y), size, Spacing, color);
    }

    public static string Fit(string? text, int fontSize, int maxWidth, UiFace face = UiFace.Strong)
    {
        if (string.IsNullOrEmpty(text) || maxWidth <= 8)
        {
            return string.Empty;
        }

        if (Width(text, fontSize, face) <= maxWidth)
        {
            return text;
        }

        const string ellipsis = "...";
        int ellipsisWidth = Width(ellipsis, fontSize, face);
        int lo = 0;
        int hi = text.Length;
        while (lo < hi)
        {
            int mid = (lo + hi + 1) / 2;
            if (Width(text[..mid], fontSize, face) + ellipsisWidth <= maxWidth)
            {
                lo = mid;
            }
            else
            {
                hi = mid - 1;
            }
        }

        return lo <= 0 ? ellipsis : text[..lo].TrimEnd() + ellipsis;
    }

    public static List<string> Wrap(string text, int fontSize, int maxWidth, UiFace face)
    {
        var lines = new List<string>();
        foreach (string paragraph in text.Split('\n'))
        {
            if (paragraph.Length == 0)
            {
                lines.Add(string.Empty);
                continue;
            }

            string remaining = paragraph;
            while (Width(remaining, fontSize, face) > maxWidth && remaining.Length > 1)
            {
                int breakAt = remaining.Length;
                while (breakAt > 1 && Width(remaining[..breakAt], fontSize, face) > maxWidth)
                {
                    int space = remaining.LastIndexOf(' ', breakAt - 1);
                    breakAt = space > 0 ? space : breakAt - 1;
                }

                lines.Add(remaining[..breakAt].TrimEnd());
                remaining = remaining[breakAt..].TrimStart();
            }

            lines.Add(remaining);
        }

        return lines;
    }

    private static Font FontOf(UiFace face) => face switch
    {
        UiFace.Regular => _regular,
        UiFace.Mono => _mono,
        _ => _strong,
    };

    private static Font LoadFace(string relative)
    {
        string path = Path.Combine(AppContext.BaseDirectory, relative);
        if (!File.Exists(path))
        {
            path = relative;
        }

        // glyphCount 0 loads the default set, which covers the ASCII kets this HUD draws.
        Font font = Raylib.LoadFontEx(path, RasterSize, null!, 0);
        Raylib.SetTextureFilter(font.Texture, TextureFilter.Bilinear);
        return font;
    }
}
