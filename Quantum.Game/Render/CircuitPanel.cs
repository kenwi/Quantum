using System.Numerics;
using Quantum.Circuit;
using Raylib_cs;

namespace Quantum.Render;

/// <summary>
/// Tweak-pane grid for <see cref="CircuitGrid"/>. The 3D view stays put.
/// </summary>
internal sealed class CircuitPanel
{
    private readonly CircuitGrid _grid;
    private Rectangle _btnCircuit;
    private Rectangle _btnClear;
    private readonly Rectangle[,] _cells = new Rectangle[CircuitGrid.Wires, CircuitGrid.Columns];

    public CircuitPanel(CircuitGrid grid) => _grid = grid;

    public bool Open => _grid.Open;

    public bool WantsMouse { get; private set; }

    public void Update(Vector2 uiMouse)
    {
        WantsMouse = false;
        Layout(UiFrame.Measure(CircuitGrid.Wires));
        if (!Raylib.IsMouseButtonPressed(MouseButton.Left))
        {
            return;
        }

        if (Contains(_btnCircuit, uiMouse))
        {
            WantsMouse = true;
            _grid.Leave();
            return;
        }

        if (Contains(_btnClear, uiMouse))
        {
            WantsMouse = true;
            _grid.Clear();
            return;
        }

        for (int wire = 0; wire < CircuitGrid.Wires; wire++)
        {
            for (int column = 0; column < CircuitGrid.Columns; column++)
            {
                if (!Contains(_cells[wire, column], uiMouse))
                {
                    continue;
                }

                WantsMouse = true;
                _grid.Click(wire, column);
                return;
            }
        }
    }

    public void Draw()
    {
        UiFrame.Metrics frame = UiFrame.Measure(CircuitGrid.Wires);
        Layout(frame);
        Rectangle panel = frame.Tweak;
        int x = (int)panel.X;
        int y = (int)panel.Y;
        int panelW = (int)panel.Width;
        bool compact = panel.Height < 220;
        int bodySize = compact ? 13 : 15;

        Raylib.DrawRectangleRec(panel, Palette.Panel);
        Raylib.DrawRectangleLines(x, y, panelW, (int)panel.Height, Palette.Grid);
        DrawButton(_btnCircuit, "Circuit", selected: true);
        DrawButton(_btnClear, "Clear", selected: false);

        int hintX = x + 12;
        int hintY = (int)_btnCircuit.Y + (int)_btnCircuit.Height + 8;
        int hintW = panelW - 24;
        UiType.Draw(
            UiFrame.Fit("Click a cell: empty, H, X.", bodySize, hintW, UiFace.Regular),
            hintX,
            hintY,
            bodySize,
            Palette.Body,
            UiFace.Regular);
        UiType.Draw(
            UiFrame.Fit("Same column, control then target: CNOT.", bodySize, hintW, UiFace.Regular),
            hintX,
            hintY + bodySize + 2,
            bodySize,
            Palette.Body,
            UiFace.Regular);

        for (int wire = 0; wire < CircuitGrid.Wires; wire++)
        {
            Rectangle sample = _cells[wire, 0];
            UiType.Draw(wire == 0 ? "q0" : "q1", x + 8, (int)sample.Y + 6, bodySize, Palette.Dim);
            for (int column = 0; column < CircuitGrid.Columns; column++)
            {
                DrawCell(_cells[wire, column], _grid.Cell(wire, column));
            }
        }
    }

    private void Layout(UiFrame.Metrics frame)
    {
        Rectangle panel = frame.Tweak;
        int x = (int)panel.X + 12;
        int w = (int)panel.Width - 24;
        bool compact = panel.Height < 220;
        int btnH = compact ? 22 : 26;
        int gap = 6;
        int y = (int)panel.Y + 8;
        int btnW = (w - gap) / 2;
        _btnCircuit = new Rectangle(x, y, btnW, btnH);
        _btnClear = new Rectangle(x + btnW + gap, y, w - btnW - gap, btnH);

        int bodySize = compact ? 13 : 15;
        int gridTop = y + btnH + 8 + (bodySize + 2) * 2 + 8;
        int labelW = 28;
        int bottom = (int)panel.Y + (int)panel.Height - 10;
        int availableH = Math.Max(36, bottom - gridTop);
        int cellGap = 4;
        int cellW = (w - labelW - cellGap * (CircuitGrid.Columns - 1)) / CircuitGrid.Columns;
        int cellH = (availableH - cellGap) / CircuitGrid.Wires;
        int cell = Math.Max(16, Math.Min(cellW, cellH));
        int originX = x + labelW;

        for (int wire = 0; wire < CircuitGrid.Wires; wire++)
        {
            for (int column = 0; column < CircuitGrid.Columns; column++)
            {
                _cells[wire, column] = new Rectangle(
                    originX + column * (cell + cellGap),
                    gridTop + wire * (cell + cellGap),
                    cell,
                    cell);
            }
        }
    }

    private static void DrawCell(Rectangle rect, CircuitGrid.Op op)
    {
        bool filled = op != CircuitGrid.Op.Empty;
        Raylib.DrawRectangleRec(rect, filled ? new Color(32, 44, 62, 255) : new Color(22, 26, 36, 255));
        Raylib.DrawRectangleLinesEx(rect, 1, filled ? Palette.Accent : Palette.Grid);
        int cx = (int)(rect.X + rect.Width * 0.5f);
        int cy = (int)(rect.Y + rect.Height * 0.5f);
        float radius = Math.Max(4f, rect.Width * 0.22f);
        switch (op)
        {
            case CircuitGrid.Op.H:
            case CircuitGrid.Op.X:
                string letter = op == CircuitGrid.Op.H ? "H" : "X";
                int size = rect.Width < 36 ? 14 : 18;
                int tw = UiType.Width(letter, size);
                UiType.Draw(letter, cx - tw / 2, cy - size / 2, size, Palette.Title);
                break;
            case CircuitGrid.Op.Control:
                Raylib.DrawCircle(cx, cy, radius, Palette.Accent);
                break;
            case CircuitGrid.Op.Target:
                Raylib.DrawCircleLines(cx, cy, radius, Palette.Accent);
                Raylib.DrawLine(cx - (int)radius, cy, cx + (int)radius, cy, Palette.Accent);
                Raylib.DrawLine(cx, cy - (int)radius, cx, cy + (int)radius, Palette.Accent);
                break;
        }
    }

    private void DrawButton(Rectangle rect, string label, bool selected)
    {
        Color fill = selected ? new Color(36, 64, 58, 255) : new Color(32, 40, 56, 255);
        Raylib.DrawRectangleRec(rect, fill);
        Raylib.DrawRectangleLinesEx(rect, 1, Palette.Accent);
        int size = rect.Width < 78 ? 14 : 18;
        int tw = UiType.Width(label, size);
        UiType.Draw(
            label,
            (int)(rect.X + (rect.Width - tw) * 0.5f),
            (int)(rect.Y + Math.Max(2, (rect.Height - size) * 0.5f)),
            size,
            Palette.Title);
    }

    private static bool Contains(Rectangle rect, Vector2 point) =>
        point.X >= rect.X && point.X <= rect.X + rect.Width &&
        point.Y >= rect.Y && point.Y <= rect.Y + rect.Height;
}
