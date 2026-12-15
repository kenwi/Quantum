using System.Numerics;
using Quantum.State;
using Raylib_cs;

namespace Quantum.Render;

/// <summary>
/// All 2D HUD draws in design resolution (see <see cref="UiCanvas"/>). Font sizes are tuned for
/// that surface; the canvas scales them to the window.
/// </summary>
internal static class Hud
{
    public static void Draw(
        SceneState scene,
        float fps,
        HoverTarget? hover,
        Vector2 uiMouse,
        ControlPanel controls,
        ScrollPopup popup,
        float uiZoom,
        float scaleToastSeconds)
    {
        int width = UiCanvas.DesignWidth;
        int height = UiCanvas.DesignHeight;

        Raylib.DrawRectangle(0, 0, width, 118, Palette.Panel);
        Raylib.DrawRectangle(0, height - 110, width, 110, Palette.Panel);

        // Auto-play progress under the title bar.
        if (!scene.Paused)
        {
            int progW = (int)((width - 56) * scene.HoldProgress);
            Raylib.DrawRectangle(28, 112, width - 56, 4, new Color(40, 46, 60, 255));
            Raylib.DrawRectangle(28, 112, progW, 4, Palette.Accent);
        }

        string progress = $"Example {scene.ExampleIndex + 1}/{scene.ExampleCount}";
        Raylib.DrawText(progress, 28, 16, 22, Palette.Dim);
        Raylib.DrawText(scene.Title, 28, 44, 40, Palette.Title);
        Raylib.DrawText(scene.Subtitle, 28, 88, 24, Palette.Accent);

        string fpsText = $"{fps:0} FPS";
        int fpsWidth = Raylib.MeasureText(fpsText, 22);
        Raylib.DrawText(fpsText, width - fpsWidth - 28, 20, 22, Palette.Dim);

        string mode = scene.Paused ? "PAUSED" : "AUTO";
        Color modeColor = scene.Paused ? Palette.State : Palette.Accent;
        Raylib.DrawText(mode, width - Raylib.MeasureText(mode, 26) - 28, 52, 26, modeColor);

        Raylib.DrawText(Wrap(scene.Explanation, 78), 28, height - 92, 22, Palette.Body);

        if (!string.IsNullOrWhiteSpace(scene.OutcomeNote))
        {
            Raylib.DrawText(scene.OutcomeNote, 28, height - 60, 20, Palette.Accent);
        }

        Raylib.DrawText(
            "I explain  H help  F clean 3D  SPACE pause  [/] step  +/- zoom  Tab wire  X/M gates  Esc quit",
            28,
            height - 28,
            16,
            Palette.Dim);

        if (scaleToastSeconds > 0f)
        {
            DrawScaleToast(uiZoom, scaleToastSeconds, width, height);
        }

        DrawQubitLegend(scene, width);
        controls.Draw(scene);

        // Hover tips under the modal; scroll popup draws last so it stays on top.
        if (!scene.ShowEli5 && !scene.ShowHelp)
        {
            DrawHoverTooltip(hover, width, height, uiMouse);
        }

        popup.Draw(scene);
        DrawMouseMarker(uiMouse, hover is not null && !scene.ShowEli5 && !scene.ShowHelp);
    }

    private static void DrawScaleToast(float uiZoom, float secondsLeft, int width, int height)
    {
        float alpha = Math.Clamp(secondsLeft / 0.35f, 0f, 1f);
        string text = $"UI scale {uiZoom * 100f:0}%";
        int size = 28;
        int tw = Raylib.MeasureText(text, size);
        int boxW = tw + 36;
        int boxH = 48;
        int x = (width - boxW) / 2;
        int y = height / 2 - 24;

        var bg = new Color(18, 22, 32, (int)(220 * alpha));
        var fg = new Color(255, 230, 160, (int)(255 * alpha));
        var edge = new Color(120, 220, 180, (int)(255 * alpha));
        Raylib.DrawRectangle(x, y, boxW, boxH, bg);
        Raylib.DrawRectangleLines(x, y, boxW, boxH, edge);
        Raylib.DrawText(text, x + 18, y + 10, size, fg);
    }

    private static void DrawHoverTooltip(HoverTarget? hover, int width, int height, Vector2 uiMouse)
    {
        if (hover is null)
        {
            return;
        }

        HoverTarget tip = hover.Value;

        const int pad = 14;
        const int titleSize = 24;
        const int bodySize = 20;
        const int maxBodyWidth = 420;

        List<string> bodyLines = WrapLines(tip.Body, 42);
        int titleW = Raylib.MeasureText(tip.Title, titleSize);
        int bodyW = 0;
        foreach (string line in bodyLines)
        {
            bodyW = Math.Max(bodyW, Raylib.MeasureText(line, bodySize));
        }

        int boxW = Math.Clamp(Math.Max(titleW, bodyW) + pad * 2, 260, maxBodyWidth + pad * 2);
        int boxH = pad * 2 + titleSize + 10 + bodyLines.Count * (bodySize + 5);

        int x = (int)uiMouse.X + 20;
        int y = (int)uiMouse.Y + 20;
        if (x + boxW > width - 12)
        {
            x = (int)uiMouse.X - boxW - 14;
        }

        if (y + boxH > height - 120)
        {
            y = (int)uiMouse.Y - boxH - 14;
        }

        x = Math.Clamp(x, 12, Math.Max(12, width - boxW - 12));
        y = Math.Clamp(y, 126, Math.Max(126, height - boxH - 120));

        Raylib.DrawRectangle(x, y, boxW, boxH, Palette.Tooltip);
        Raylib.DrawRectangleLines(x, y, boxW, boxH, Palette.Accent);
        Raylib.DrawRectangle(x, y, 5, boxH, Palette.State);

        Raylib.DrawText(tip.Title, x + pad, y + pad, titleSize, Palette.Title);
        int lineY = y + pad + titleSize + 10;
        foreach (string line in bodyLines)
        {
            Raylib.DrawText(line, x + pad, lineY, bodySize, Palette.Body);
            lineY += bodySize + 5;
        }
    }

    private static void DrawMouseMarker(Vector2 uiMouse, bool active)
    {
        Color color = active ? Palette.StateGlow : Palette.Accent;
        Raylib.DrawCircleV(uiMouse, active ? 6f : 4.5f, color);
        Raylib.DrawCircleLinesV(uiMouse, active ? 16f : 12f, color);
    }

    private static void DrawQubitLegend(SceneState scene, int width)
    {
        const int panelWidth = 340;
        int x = width - panelWidth - 20;
        int y = 130;
        int rowHeight = 64;
        int panelHeight = 28 + scene.Qubits.Count * rowHeight;

        Raylib.DrawRectangle(x, y, panelWidth, panelHeight, Palette.Panel);
        Raylib.DrawRectangleLines(x, y, panelWidth, panelHeight, Palette.Grid);
        Raylib.DrawText("Live state", x + 14, y + 10, 22, Palette.Accent);

        for (int i = 0; i < scene.Qubits.Count; i++)
        {
            QubitView q = scene.Qubits[i];
            int rowY = y + 36 + i * rowHeight;
            bool active = i == scene.ActiveQubit;
            if (active)
            {
                Raylib.DrawRectangle(x + 4, rowY - 4, panelWidth - 8, rowHeight - 4, new Color(40, 55, 70, 180));
            }

            Raylib.DrawText(active ? $"> {q.Label}" : q.Label, x + 14, rowY, 22, active ? Palette.State : Palette.Title);
            Raylib.DrawText(
                $"P0={q.Probability0:0.000}  P1={q.Probability1:0.000}",
                x + 14,
                rowY + 24,
                18,
                Palette.Body);

            int barX = x + 14;
            int barY = rowY + 46;
            int barW = panelWidth - 28;
            Raylib.DrawRectangle(barX, barY, barW, 8, new Color(40, 46, 60, 255));
            int w0 = (int)(barW * q.Probability0);
            Raylib.DrawRectangle(barX, barY, w0, 8, Palette.Amp0);
            Raylib.DrawRectangle(barX + w0, barY, barW - w0, 8, Palette.Amp1);
        }
    }

    private static string Wrap(string text, int maxChars)
    {
        if (text.Length <= maxChars)
        {
            return text;
        }

        int breakAt = text.LastIndexOf(' ', maxChars);
        if (breakAt <= 0)
        {
            breakAt = maxChars;
        }

        return text[..breakAt] + "...";
    }

    private static List<string> WrapLines(string text, int maxChars)
    {
        var lines = new List<string>();
        string remaining = text;
        while (remaining.Length > maxChars)
        {
            int breakAt = remaining.LastIndexOf(' ', maxChars);
            if (breakAt <= 0)
            {
                breakAt = maxChars;
            }

            lines.Add(remaining[..breakAt].TrimEnd());
            remaining = remaining[breakAt..].TrimStart();
        }

        if (remaining.Length > 0)
        {
            lines.Add(remaining);
        }

        return lines;
    }
}
