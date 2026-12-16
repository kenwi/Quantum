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
        CircuitPanel circuit,
        ScrollPopup popup,
        float uiZoom,
        float scaleToastSeconds,
        IReadOnlyList<StateVisualizer.KetAnchor> ketAnchors,
        string cameraMode)
    {
        UiFrame.Metrics frame = UiFrame.Measure(scene.Qubits.Count, circuit.Open);
        int width = frame.Width;
        int height = frame.Height;

        bool tidy = circuit.Open && circuit.Tidy;
        if (!tidy)
        {
            Raylib.DrawRectangle(0, 0, width, frame.Top, Palette.Panel);
            Raylib.DrawRectangle(0, height - frame.Bottom, width, frame.Bottom, Palette.Panel);
        }

        if (!tidy && !scene.Paused)
        {
            int trackW = width - frame.Margin * 2;
            int progW = (int)(trackW * scene.HoldProgress);
            int barY = frame.Top - 4;
            Raylib.DrawRectangle(frame.Margin, barY, trackW, 3, new Color(40, 46, 60, 255));
            Raylib.DrawRectangle(frame.Margin, barY, progW, 3, Palette.Accent);
        }

        if (!tidy)
        {
            int exampleSize = frame.SmallSize;
            string progress = scene.ExampleCount <= 0
                ? "Circuit"
                : $"Example {scene.ExampleIndex + 1}/{scene.ExampleCount}";
            int exampleMax = (int)frame.Help.X - frame.Margin - 8;
            UiType.Draw(UiFrame.Fit(progress, exampleSize, exampleMax), frame.Margin, frame.Margin + 3, exampleSize, Palette.Dim);

            int titleY = frame.Margin + (int)frame.Help.Height + 6;
            int statusW = 120;
            int titleMax = width - frame.Margin * 2 - statusW - 8;
            UiType.Draw(UiFrame.Fit(scene.Title, frame.TitleSize, titleMax), frame.Margin, titleY, frame.TitleSize, Palette.Title);

            string fpsText = $"{fps:0} FPS";
            UiType.Draw(
                UiFrame.Fit(fpsText, frame.SmallSize, statusW),
                width - frame.Margin - statusW,
                titleY + 4,
                frame.SmallSize,
                Palette.Dim);

            int subY = titleY + frame.TitleSize + 4;
            string mode = scene.Paused ? "PAUSED" : "AUTO";
            int modeW = UiType.Width(mode, frame.SubSize) + 8;
            int camW = UiType.Width(cameraMode, frame.SubSize) + 8;
            int subMax = width - frame.Margin * 2 - modeW - camW - 16;
            UiType.Draw(
                UiFrame.Fit(scene.Subtitle, frame.SubSize, subMax, UiFace.Regular),
                frame.Margin,
                subY,
                frame.SubSize,
                Palette.Accent,
                UiFace.Regular);
            UiType.Draw(mode, width - frame.Margin - modeW + 8, subY, frame.SubSize, scene.Paused ? Palette.State : Palette.Accent);
            UiType.Draw(cameraMode, width - frame.Margin - modeW - camW - 8, subY, frame.SubSize, Palette.Title);
            DrawRecipe(scene, frame, subY + frame.SubSize + 8);

            string footer = string.IsNullOrWhiteSpace(scene.OutcomeNote) ? scene.Explanation : scene.OutcomeNote;
            Color footerColor = string.IsNullOrWhiteSpace(scene.OutcomeNote) ? Palette.Body : Palette.Accent;
            UiType.Draw(
                UiFrame.Fit(footer, frame.BodySize, (int)frame.Explain.Width, UiFace.Regular),
                (int)frame.Explain.X,
                (int)frame.Explain.Y,
                frame.BodySize,
                footerColor,
                UiFace.Regular);

            UiType.Draw(
                frame.HotkeyLine,
                (int)frame.Hotkeys.X,
                (int)frame.Hotkeys.Y,
                frame.HotkeySize,
                Palette.Dim);
            if (!string.IsNullOrEmpty(frame.HotkeyLine2))
            {
                UiType.Draw(
                    frame.HotkeyLine2,
                    (int)frame.Hotkeys.X,
                    (int)frame.Hotkeys.Y + frame.HotkeySize + 2,
                    frame.HotkeySize,
                    Palette.Dim);
            }
        }
        else
        {
            UiType.Draw(cameraMode, frame.Margin, frame.Margin, frame.SubSize, Palette.Title);
        }

        DrawQubitLegend(scene, frame);
        DrawKetLabels(ketAnchors, frame, scene);
        if (circuit.Open)
        {
            circuit.Draw();
            if (!circuit.GridShown)
            {
                DrawGridHint(frame);
            }
        }
        else
        {
            controls.Draw(scene);
        }

        if (scaleToastSeconds > 0f)
        {
            DrawScaleToast(uiZoom, scaleToastSeconds, frame.TooltipSlot);
        }

        // Hover tips stay in the open slot. The scroll popup draws last so it covers them.
        if (!scene.ShowEli5 && !scene.ShowHelp)
        {
            DrawHoverTooltip(hover, frame, uiMouse, circuit.Open);
        }

        popup.Draw(scene);
        if (!scene.ShowEli5 && !scene.ShowHelp && !OverChrome(uiMouse, frame))
        {
            DrawMouseMarker(uiMouse, hover is not null);
        }
    }

    private static void DrawGridHint(UiFrame.Metrics frame)
    {
        const string hint = "Enter shows the circuit grid";
        int size = frame.BodySize;
        int tw = UiType.Width(hint, size, UiFace.Regular);
        int x = frame.Margin;
        int y = (int)frame.Tweak.Y + 8;
        Raylib.DrawRectangle(x, y, tw + 20, size + 12, new Color(18, 22, 32, 220));
        UiType.Draw(hint, x + 10, y + 6, size, Palette.Title, UiFace.Regular);
    }

    private static void DrawRecipe(SceneState scene, UiFrame.Metrics frame, int y)
    {
        if (scene.Recipe.Count == 0)
        {
            return;
        }

        int x = frame.Margin;
        int right = (int)frame.Live.X - 12;
        foreach (string gate in scene.Recipe)
        {
            int tw = Math.Max(28, UiType.Width(gate, 16) + 16);
            if (x + tw > right)
            {
                break;
            }

            Raylib.DrawRectangle(x, y, tw, 26, Palette.Tooltip);
            Raylib.DrawRectangleLines(x, y, tw, 26, Palette.Accent);
            UiType.Draw(gate, x + 8, y + 4, 16, Palette.Title);
            x += tw + 8;
        }
    }

    private static void DrawScaleToast(float uiZoom, float secondsLeft, Rectangle slot)
    {
        float alpha = Math.Clamp(secondsLeft / 0.35f, 0f, 1f);
        string text = $"UI scale {uiZoom * 100f:0}%";
        int size = 22;
        int tw = UiType.Width(text, size);
        int boxW = Math.Min(tw + 36, Math.Max(48, (int)slot.Width));
        int boxH = Math.Min(44, Math.Max(28, (int)slot.Height));
        int x = (int)(slot.X + (slot.Width - boxW) * 0.5f);
        int y = (int)(slot.Y + (slot.Height - boxH) * 0.5f);

        var bg = new Color(18, 22, 32, (int)(220 * alpha));
        var fg = new Color(255, 230, 160, (int)(255 * alpha));
        var edge = new Color(120, 220, 180, (int)(255 * alpha));
        Raylib.DrawRectangle(x, y, boxW, boxH, bg);
        Raylib.DrawRectangleLines(x, y, boxW, boxH, edge);
        UiType.Draw(text, x + 18, y + 10, size, fg);
    }

    private static void DrawHoverTooltip(HoverTarget? hover, UiFrame.Metrics frame, Vector2 uiMouse, bool besidePointer)
    {
        Rectangle slot = frame.TooltipSlot;
        if (hover is null || (!besidePointer && (slot.Width < 80 || slot.Height < 36)))
        {
            return;
        }

        HoverTarget tip = hover.Value;
        const int pad = 16;
        int rightLimit = (int)frame.Live.X - 14;
        int roomW = besidePointer ? 520 : Math.Max(80, (int)slot.Width - 8);
        if (!besidePointer)
        {
            roomW = Math.Min(roomW, Math.Max(80, rightLimit - (int)slot.X));
        }

        int roomH = besidePointer ? 280 : Math.Max(36, (int)slot.Height - 8);
        int titleSize = besidePointer ? 28 : roomH < 120 ? 16 : 20;
        int bodySize = besidePointer ? 24 : roomH < 120 ? 14 : 16;
        int maxText = besidePointer
            ? 480
            : Math.Max(40, Math.Min(420, roomW - pad * 2));
        int maxLines = Math.Max(1, (roomH - pad * 2 - titleSize - 8) / (bodySize + 4));

        List<string> bodyLines = UiType.Wrap(tip.Body, bodySize, maxText, UiFace.Regular);
        if (bodyLines.Count > maxLines)
        {
            bodyLines = bodyLines.GetRange(0, maxLines);
            bodyLines[^1] = UiFrame.Fit(bodyLines[^1], bodySize, maxText);
        }

        int boxW = Math.Min(roomW, maxText + pad * 2);
        int boxH = Math.Min(roomH, pad * 2 + titleSize + 8 + bodyLines.Count * (bodySize + 6));
        if (besidePointer)
        {
            int textW = UiType.Width(tip.Title, titleSize);
            foreach (string line in bodyLines)
            {
                textW = Math.Max(textW, UiType.Width(line, bodySize, UiFace.Regular));
            }

            boxW = textW + pad * 2;
            boxH = pad * 2 + titleSize + 8 + Math.Max(1, bodyLines.Count) * (bodySize + 6);
        }

        int x;
        int y;
        if (besidePointer)
        {
            x = (int)uiMouse.X + 22;
            y = (int)uiMouse.Y - boxH / 2;
            if (x + boxW > frame.Width - 8)
            {
                x = Math.Max(8, (int)uiMouse.X - boxW - 16);
            }

            y = Math.Clamp(y, 8, Math.Max(8, frame.Height - boxH - 8));
        }
        else
        {
            int bottomLimit = (int)frame.Tweak.Y - 14;
            x = Math.Min((int)slot.X + (int)slot.Width - boxW, rightLimit - boxW);
            y = (int)slot.Y + 4;
            x = Math.Clamp(x, (int)slot.X, Math.Max((int)slot.X, rightLimit - boxW));
            if (y + boxH > bottomLimit)
            {
                y = Math.Max((int)frame.Top + 8, bottomLimit - boxH);
            }
        }

        Raylib.DrawRectangle(x, y, boxW, boxH, Palette.Tooltip);
        Raylib.DrawRectangleLines(x, y, boxW, boxH, Palette.Accent);
        Raylib.DrawRectangle(x, y, 5, boxH, Palette.State);

        UiType.Draw(UiFrame.Fit(tip.Title, titleSize, maxText), x + pad, y + pad, titleSize, Palette.Title);
        int lineY = y + pad + titleSize + 8;
        foreach (string line in bodyLines)
        {
            UiType.Draw(line, x + pad, lineY, bodySize, Palette.Body, UiFace.Regular);
            lineY += bodySize + 6;
        }
    }

    private static void DrawKetLabels(
        IReadOnlyList<StateVisualizer.KetAnchor> kets,
        UiFrame.Metrics frame,
        SceneState scene)
    {
        int size = frame.BodySize;
        int sw = Math.Max(1, Raylib.GetScreenWidth());
        int sh = Math.Max(1, Raylib.GetScreenHeight());
        Rectangle[] bands =
        [
            new Rectangle(0, 0, frame.Width, frame.Top),
            new Rectangle(0, frame.Height - frame.Bottom, frame.Width, frame.Bottom),
            frame.Live,
            frame.Tweak,
        ];

        foreach (StateVisualizer.KetAnchor ket in kets)
        {
            int tw = UiType.Width(ket.Text, size, UiFace.Mono);
            var box = new Rectangle(
                ket.Screen.X / sw * frame.Width - tw * 0.5f,
                ket.Screen.Y / sh * frame.Height - size * 0.5f,
                tw + 4,
                size);
            if (!KetClear(ref box, bands, frame.Width, frame.Height))
            {
                continue;
            }

            UiType.Draw(ket.Text, (int)box.X, (int)box.Y, size, Palette.Title, UiFace.Mono);
            if (scene.ShowShots && ket.Wire == scene.ShotWire)
            {
                string count = (ket.Outcome == 0 ? scene.Shot0 : scene.Shot1).ToString();
                int countSize = Math.Max(14, size - 2);
                UiType.Draw(count, (int)box.X, (int)box.Y - countSize - 4, countSize, Palette.Accent, UiFace.Regular);
            }
        }
    }

    private static bool KetClear(ref Rectangle box, Rectangle[] bands, int width, int height)
    {
        for (int pass = 0; pass < 6; pass++)
        {
            bool hit = false;
            foreach (Rectangle band in bands)
            {
                if (box.X >= band.X + band.Width || box.X + box.Width <= band.X ||
                    box.Y >= band.Y + band.Height || box.Y + box.Height <= band.Y)
                {
                    continue;
                }

                hit = true;
                float cx = box.X + box.Width * 0.5f;
                float cy = box.Y + box.Height * 0.5f;
                float bcx = band.X + band.Width * 0.5f;
                float bcy = band.Y + band.Height * 0.5f;
                if (MathF.Abs(cy - bcy) >= MathF.Abs(cx - bcx))
                {
                    box.Y = cy < bcy ? band.Y - box.Height - 6f : band.Y + band.Height + 6f;
                }
                else
                {
                    box.X = cx < bcx ? band.X - box.Width - 6f : band.X + band.Width + 6f;
                }
            }

            if (!hit)
            {
                return box.X >= 0 && box.Y >= 0 && box.X + box.Width <= width && box.Y + box.Height <= height;
            }
        }

        return false;
    }

    private static bool OverChrome(Vector2 point, UiFrame.Metrics frame)
    {
        return point.Y < frame.Top ||
               point.Y > frame.Height - frame.Bottom ||
               Contains(frame.Live, point) ||
               Contains(frame.Tweak, point);
    }

    private static bool Contains(Rectangle rect, Vector2 point) =>
        point.X >= rect.X && point.X <= rect.X + rect.Width &&
        point.Y >= rect.Y && point.Y <= rect.Y + rect.Height;

    private static void DrawMouseMarker(Vector2 uiMouse, bool active)
    {
        Color color = active ? Palette.StateGlow : Palette.Accent;
        Raylib.DrawCircleV(uiMouse, active ? 6f : 4.5f, color);
        Raylib.DrawCircleLinesV(uiMouse, active ? 16f : 12f, color);
    }

    private static void DrawQubitLegend(SceneState scene, UiFrame.Metrics frame)
    {
        Rectangle panel = frame.Live;
        int x = (int)panel.X;
        int y = (int)panel.Y;
        int panelWidth = (int)panel.Width;
        int rowHeight = frame.LiveRowHeight;

        Raylib.DrawRectangleRec(panel, Palette.Panel);
        Raylib.DrawRectangleLines(x, y, panelWidth, (int)panel.Height, Palette.Grid);
        UiType.Draw("Live state", x + 12, y + 8, frame.SmallSize + 2, Palette.Accent);

        int labelSize = Math.Max(14, frame.SmallSize + 2);
        int probSize = Math.Max(12, frame.SmallSize);
        for (int i = 0; i < scene.Qubits.Count; i++)
        {
            QubitView q = scene.Qubits[i];
            int rowY = y + 28 + i * rowHeight;
            if (rowY + rowHeight > y + panel.Height)
            {
                break;
            }

            bool active = i == scene.ActiveQubit;
            if (active)
            {
                Raylib.DrawRectangle(x + 4, rowY, panelWidth - 8, rowHeight - 4, new Color(40, 55, 70, 180));
            }

            int textMax = panelWidth - 24;
            UiType.Draw(
                UiFrame.Fit(active ? $"> {q.Label}" : q.Label, labelSize, textMax),
                x + 12,
                rowY + 2,
                labelSize,
                active ? Palette.State : Palette.Title);
            UiType.Draw(
                UiFrame.Fit(
                    $"P0={q.Probability0:0.000}  P1={q.Probability1:0.000}  P(+)={q.ProbabilityPlus:0.000}",
                    probSize,
                    textMax,
                    UiFace.Regular),
                x + 12,
                rowY + labelSize + 4,
                probSize,
                Palette.Body,
                UiFace.Regular);

            int barX = x + 12;
            int barY = rowY + rowHeight - 12;
            int barW = panelWidth - 24;
            Raylib.DrawRectangle(barX, barY, barW, 6, new Color(40, 46, 60, 255));
            int w0 = (int)(barW * q.Probability0);
            Raylib.DrawRectangle(barX, barY, w0, 6, Palette.Amp0);
            Raylib.DrawRectangle(barX + w0, barY, barW - w0, 6, Palette.Amp1);
        }
    }

}
