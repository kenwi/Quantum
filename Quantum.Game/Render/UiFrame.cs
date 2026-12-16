using Raylib_cs;

namespace Quantum.Render;

/// <summary>
/// One layout pass for the HUD. Every panel, chip, and the popup read these rectangles
/// so a smaller design surface (UI zoomed in) still keeps them off each other.
/// </summary>
internal static class UiFrame
{
    internal readonly record struct Metrics(
        int Width,
        int Height,
        int Top,
        int Bottom,
        int TitleSize,
        int SubSize,
        int BodySize,
        int SmallSize,
        int Margin,
        Rectangle Help,
        Rectangle Info,
        Rectangle Hud,
        Rectangle Live,
        Rectangle Tweak,
        Rectangle Explain,
        Rectangle Hotkeys,
        Rectangle Popup,
        Rectangle TooltipSlot,
        int LiveRowHeight,
        int HotkeySize,
        string HotkeyLine,
        string HotkeyLine2);

    public const string Hotkeys =
        "I explain   H help   F clean 3D   SPACE pause   [ ] step   +/- zoom   Tab wire   X/M gates   Esc quit";

    public static Metrics Measure(int qubitCount)
    {
        int width = Math.Max(320, UiCanvas.DesignWidth);
        int height = Math.Max(200, UiCanvas.DesignHeight);
        bool tight = height < 520 || width < 860;
        int margin = tight ? 10 : 16;

        int titleSize = tight ? 22 : 32;
        int subSize = tight ? 15 : 20;
        int bodySize = tight ? 15 : 20;
        int smallSize = tight ? 13 : 16;
        int chipH = tight ? 22 : 26;
        int chipGap = 6;
        int helpW = tight ? 58 : 72;
        int infoW = tight ? 36 : 44;
        int hudW = tight ? 58 : 72;
        int chipsW = helpW + infoW + hudW + chipGap * 2;

        int chipX = width - margin - chipsW;
        var help = new Rectangle(chipX, margin, helpW, chipH);
        var info = new Rectangle(chipX + helpW + chipGap, margin, infoW, chipH);
        var hud = new Rectangle(info.X + infoW + chipGap, margin, hudW, chipH);

        int titleY = margin + chipH + 6;
        int subY = titleY + titleSize + 4;
        int top = subY + subSize + (tight ? 8 : 12);

        int lineW = width - margin * 2;
        int hotkeySize = smallSize;
        string hotkeyLine = Hotkeys;
        string hotkeyLine2 = string.Empty;
        if (Raylib.MeasureText(hotkeyLine, hotkeySize) > lineW)
        {
            while (hotkeySize > 12 && Raylib.MeasureText(hotkeyLine, hotkeySize) > lineW)
            {
                hotkeySize--;
            }

            if (Raylib.MeasureText(hotkeyLine, hotkeySize) > lineW)
            {
                (hotkeyLine, hotkeyLine2) = SplitHotkeys(hotkeySize, lineW);
                while (hotkeySize > 11 &&
                       (Raylib.MeasureText(hotkeyLine, hotkeySize) > lineW ||
                        Raylib.MeasureText(hotkeyLine2, hotkeySize) > lineW))
                {
                    hotkeySize--;
                    (hotkeyLine, hotkeyLine2) = SplitHotkeys(hotkeySize, lineW);
                }
            }
        }

        int explainH = bodySize + 2;
        int hotkeyH = string.IsNullOrEmpty(hotkeyLine2) ? hotkeySize + 2 : hotkeySize * 2 + 6;
        int bottom = (tight ? 8 : 12) + explainH + 4 + hotkeyH + (tight ? 6 : 10);
        var explain = new Rectangle(margin, height - bottom + (tight ? 6 : 10), width - margin * 2, explainH);
        var hotkeys = new Rectangle(margin, explain.Y + explainH + 4, width - margin * 2, hotkeyH);

        int gap = margin;
        int inner = width - margin * 2 - gap;
        int tweakW = Math.Min(tight ? 300 : 360, (int)(inner * 0.56f));
        int liveW = inner - tweakW;
        liveW = Math.Clamp(liveW, 150, tight ? 260 : 340);
        tweakW = inner - liveW;

        int rows = Math.Max(1, qubitCount);
        int rowH = tight ? 42 : 56;
        int liveH = 28 + rows * rowH;
        int middle = height - top - bottom;
        int maxSide = Math.Max(96, middle - gap * 2);
        liveH = Math.Min(liveH, maxSide);
        rowH = Math.Max(28, (liveH - 28) / rows);

        int tweakH = Math.Min(tight ? 168 : 236, maxSide);
        var live = new Rectangle(width - margin - liveW, top + gap, liveW, liveH);
        var tweak = new Rectangle(margin, height - bottom - tweakH - gap, tweakW, tweakH);

        // Side panels share a horizontal band. Keep a gap so they never cross.
        if (tweak.X + tweak.Width + gap > live.X)
        {
            int share = width - margin * 2 - gap;
            tweakW = share / 2;
            liveW = share - tweakW;
            live = new Rectangle(width - margin - liveW, live.Y, liveW, live.Height);
            tweak = new Rectangle(margin, tweak.Y, tweakW, tweak.Height);
        }

        int popW = Math.Min(tight ? 560 : 720, width - margin * 2);
        int bandTop = top + (tight ? 4 : 8);
        int bandBottom = height - bottom - (tight ? 4 : 8);
        int available = Math.Max(120, bandBottom - bandTop);
        int popH = Math.Min(tight ? available : Math.Min(640, available), available);
        var popup = new Rectangle(
            (width - popW) / 2f,
            bandTop + (available - popH) / 2f,
            popW,
            popH);

        // Open band under the header, left of the live-state panel, above the tweak panel.
        float slotX = margin;
        float slotRight = live.X - 16;
        float slotY = top + 10;
        float slotBottom = tweak.Y - 16;
        if (slotBottom - slotY < 48)
        {
            slotY = live.Y + live.Height + 12;
            slotBottom = tweak.Y - 12;
            slotX = tweak.X + tweak.Width + 12;
            slotRight = width - margin;
        }

        var slot = new Rectangle(
            slotX,
            slotY,
            Math.Max(48, slotRight - slotX),
            Math.Max(36, slotBottom - slotY));

        return new Metrics(
            width,
            height,
            top,
            bottom,
            titleSize,
            subSize,
            bodySize,
            smallSize,
            margin,
            help,
            info,
            hud,
            live,
            tweak,
            explain,
            hotkeys,
            popup,
            slot,
            rowH,
            hotkeySize,
            hotkeyLine,
            hotkeyLine2);
    }

    /// <summary>
    /// Break the hotkey line on its wide gaps so both pieces fit. Never ends on an ellipsis.
    /// </summary>
    private static (string First, string Second) SplitHotkeys(int fontSize, int maxWidth)
    {
        string[] parts = Hotkeys.Split("   ", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var first = new List<string>();
        var second = new List<string>();
        foreach (string part in parts)
        {
            string trial = first.Count == 0 ? part : string.Join("   ", first) + "   " + part;
            if (second.Count == 0 && Raylib.MeasureText(trial, fontSize) <= maxWidth)
            {
                first.Add(part);
            }
            else
            {
                second.Add(part);
            }
        }

        if (first.Count == 0 && second.Count > 0)
        {
            first.Add(second[0]);
            second.RemoveAt(0);
        }

        return (string.Join("   ", first), string.Join("   ", second));
    }

    public static string Fit(string? text, int fontSize, int maxWidth)
    {
        if (string.IsNullOrEmpty(text) || maxWidth <= 8)
        {
            return string.Empty;
        }

        if (Raylib.MeasureText(text, fontSize) <= maxWidth)
        {
            return text;
        }

        const string ellipsis = "...";
        int ellipsisWidth = Raylib.MeasureText(ellipsis, fontSize);
        int lo = 0;
        int hi = text.Length;
        while (lo < hi)
        {
            int mid = (lo + hi + 1) / 2;
            if (Raylib.MeasureText(text[..mid], fontSize) + ellipsisWidth <= maxWidth)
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
}
