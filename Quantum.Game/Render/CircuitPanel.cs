using System.Numerics;
using Quantum.Circuit;
using Raylib_cs;

namespace Quantum.Render;

/// <summary>
/// Circuit grid with a live readout on every column. The 3D view stays behind it.
/// </summary>
internal sealed class CircuitPanel
{
    private enum DragKind
    {
        None,
        H,
        X,
        Cnot,
    }

    private readonly CircuitGrid _grid;
    private Rectangle _band;
    private Rectangle _btnCircuit;
    private Rectangle _btnClear;
    private Rectangle _palH;
    private Rectangle _palX;
    private Rectangle _palCx;
    private readonly Rectangle[,] _cells = new Rectangle[CircuitGrid.Wires, CircuitGrid.Columns];
    private readonly Rectangle[,] _bloch = new Rectangle[CircuitGrid.Wires, CircuitGrid.Columns];
    private readonly Rectangle[] _chance = new Rectangle[CircuitGrid.Columns];
    private DragKind _drag;
    private Vector2 _uiMouse;

    public CircuitPanel(CircuitGrid grid) => _grid = grid;

    public bool Open => _grid.Open;

    public bool GridShown => _grid.GridShown;

    public bool WantsMouse { get; private set; }

    public void Update(Vector2 uiMouse)
    {
        _uiMouse = uiMouse;
        WantsMouse = false;
        if (!_grid.GridShown)
        {
            _drag = DragKind.None;
            return;
        }

        Layout(UiFrame.Measure(CircuitGrid.Wires));

        bool pressed = Raylib.IsMouseButtonPressed(MouseButton.Left);
        bool released = Raylib.IsMouseButtonReleased(MouseButton.Left);
        if (_drag != DragKind.None)
        {
            WantsMouse = true;
            if (released)
            {
                if (HitCell(uiMouse, out int wire, out int column))
                {
                    CircuitGrid.Drop drop = _drag switch
                    {
                        DragKind.X => CircuitGrid.Drop.X,
                        DragKind.Cnot => CircuitGrid.Drop.Cnot,
                        _ => CircuitGrid.Drop.H,
                    };
                    _grid.DropOn(wire, column, drop);
                }

                _drag = DragKind.None;
            }

            return;
        }

        if (!pressed)
        {
            return;
        }

        if (Contains(_palH, uiMouse))
        {
            BeginDrag(DragKind.H);
            return;
        }

        if (Contains(_palX, uiMouse))
        {
            BeginDrag(DragKind.X);
            return;
        }

        if (Contains(_palCx, uiMouse))
        {
            BeginDrag(DragKind.Cnot);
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

        if (HitCell(uiMouse, out int hitWire, out int hitColumn))
        {
            WantsMouse = true;
            _grid.Click(hitWire, hitColumn);
        }
    }

    public void Draw()
    {
        if (!_grid.GridShown)
        {
            return;
        }

        UiFrame.Metrics frame = UiFrame.Measure(CircuitGrid.Wires);
        Layout(frame);
        CircuitGrid.ColumnReadout[] readouts = _grid.Readouts();
        bool compact = _band.Height < 240;
        int bodySize = compact ? 13 : 15;

        Raylib.DrawRectangleRec(_band, new Color(18, 22, 32, 255));
        Raylib.DrawRectangleLinesEx(_band, 1, Palette.Grid);
        DrawButton(_btnCircuit, "Circuit", selected: true);
        DrawButton(_btnClear, "Clear", selected: false);
        DrawButton(_palH, "H", selected: false);
        DrawButton(_palX, "X", selected: false);
        DrawButton(_palCx, "CX", selected: false);

        int hintX = (int)_palCx.X + (int)_palCx.Width + 10;
        int hintW = Math.Max(40, (int)_band.X + (int)_band.Width - hintX - 8);
        UiType.Draw(
            UiFrame.Fit("Drag onto the grid. Each column is the state so far.", bodySize, hintW, UiFace.Regular),
            hintX,
            (int)_btnCircuit.Y + 4,
            bodySize,
            Palette.Body,
            UiFace.Regular);

        for (int wire = 0; wire < CircuitGrid.Wires; wire++)
        {
            Rectangle sample = _cells[wire, 0];
            UiType.Draw(wire == 0 ? "q0" : "q1", (int)_band.X + 8, (int)sample.Y + 4, bodySize, Palette.Dim);
            for (int column = 0; column < CircuitGrid.Columns; column++)
            {
                DrawCell(_cells[wire, column], _grid.Cell(wire, column));
                CircuitGrid.WireReadout readout = wire == 0 ? readouts[column].Top : readouts[column].Bottom;
                DrawBloch(_bloch[wire, column], readout);
            }
        }

        for (int column = 0; column < CircuitGrid.Columns; column++)
        {
            DrawChances(_chance[column], readouts[column]);
        }

        if (_drag != DragKind.None)
        {
            string label = _drag switch
            {
                DragKind.X => "X",
                DragKind.Cnot => "CX",
                _ => "H",
            };
            var ghost = new Rectangle(_uiMouse.X - 18, _uiMouse.Y - 14, 36, 28);
            DrawButton(ghost, label, selected: true);
        }
    }

    private void BeginDrag(DragKind kind)
    {
        WantsMouse = true;
        _drag = kind;
    }

    private void Layout(UiFrame.Metrics frame)
    {
        float right = frame.Live.X - 12;
        float bottom = frame.Height - frame.Bottom - 8;
        float top = frame.Tweak.Y;
        if (bottom - top < 180)
        {
            top = Math.Max(frame.Top + 8, bottom - 220);
        }

        _band = new Rectangle(frame.Margin, top, Math.Max(280, right - frame.Margin), bottom - top);

        int x = (int)_band.X + 10;
        int w = (int)_band.Width - 20;
        bool compact = _band.Height < 240;
        int btnH = compact ? 22 : 26;
        int gap = 6;
        int y = (int)_band.Y + 8;
        int btnW = compact ? 72 : 88;
        _btnCircuit = new Rectangle(x, y, btnW, btnH);
        _btnClear = new Rectangle(x + btnW + gap, y, btnW, btnH);
        int palX = (int)_btnClear.X + btnW + gap * 2;
        int palW = compact ? 36 : 44;
        _palH = new Rectangle(palX, y, palW, btnH);
        _palX = new Rectangle(palX + palW + gap, y, palW, btnH);
        _palCx = new Rectangle(palX + (palW + gap) * 2, y, palW + 8, btnH);

        int labelW = 28;
        int gridTop = y + btnH + 10;
        int gridBottom = (int)_band.Y + (int)_band.Height - 8;
        int chanceH = compact ? 36 : 46;
        int cellGap = 6;
        int colGap = 8;
        int availableH = Math.Max(48, gridBottom - gridTop - chanceH - 6);
        int availableW = w - labelW;
        int colW = (availableW - colGap * (CircuitGrid.Columns - 1)) / CircuitGrid.Columns;
        int cellH = (availableH - cellGap) / CircuitGrid.Wires;
        int gateW = Math.Max(22, (int)(colW * 0.58f));
        int blochW = Math.Max(16, colW - gateW - 4);
        cellH = Math.Max(18, Math.Min(cellH, compact ? 36 : 48));
        int originX = x + labelW;

        for (int column = 0; column < CircuitGrid.Columns; column++)
        {
            int colX = originX + column * (colW + colGap);
            for (int wire = 0; wire < CircuitGrid.Wires; wire++)
            {
                int cellY = gridTop + wire * (cellH + cellGap);
                _cells[wire, column] = new Rectangle(colX, cellY, gateW, cellH);
                _bloch[wire, column] = new Rectangle(colX + gateW + 3, cellY, blochW, cellH);
            }

            int barsY = gridTop + CircuitGrid.Wires * (cellH + cellGap);
            _chance[column] = new Rectangle(colX, barsY, gateW, chanceH);
        }
    }

    private bool HitCell(Vector2 point, out int wire, out int column)
    {
        for (wire = 0; wire < CircuitGrid.Wires; wire++)
        {
            for (column = 0; column < CircuitGrid.Columns; column++)
            {
                if (Contains(_cells[wire, column], point) || Contains(_bloch[wire, column], point))
                {
                    return true;
                }
            }
        }

        wire = -1;
        column = -1;
        return false;
    }

    private static void DrawCell(Rectangle rect, CircuitGrid.Op op)
    {
        bool filled = op != CircuitGrid.Op.Empty;
        Raylib.DrawRectangleRec(rect, filled ? new Color(32, 44, 62, 255) : new Color(22, 26, 36, 255));
        Raylib.DrawRectangleLinesEx(rect, 1, filled ? Palette.Accent : Palette.Grid);
        int cx = (int)(rect.X + rect.Width * 0.5f);
        int cy = (int)(rect.Y + rect.Height * 0.5f);
        float radius = Math.Max(4f, Math.Min(rect.Width, rect.Height) * 0.22f);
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

    private static void DrawBloch(Rectangle box, CircuitGrid.WireReadout wire)
    {
        float radius = Math.Max(6f, Math.Min(box.Width, box.Height) * 0.42f);
        int cx = (int)(box.X + box.Width * 0.5f);
        int cy = (int)(box.Y + box.Height * 0.5f);
        Raylib.DrawCircleLines(cx, cy, radius, Palette.SphereWire);
        Raylib.DrawLine(cx - (int)radius, cy, cx + (int)radius, cy, Palette.Grid);
        Raylib.DrawLine(cx, cy - (int)radius, cx, cy + (int)radius, Palette.Grid);
        if (wire.Length < 0.2f)
        {
            Raylib.DrawCircle(cx, cy, Math.Max(2.5f, radius * 0.28f), Palette.StateGlow);
            return;
        }

        float scale = radius * 0.82f / Math.Max(wire.Length, 0.001f);
        int tipX = cx + (int)(wire.X * scale);
        int tipY = cy - (int)(wire.Z * scale);
        Raylib.DrawLine(cx, cy, tipX, tipY, Palette.State);
        Raylib.DrawCircle(tipX, tipY, Math.Max(2f, radius * 0.22f), Palette.StateGlow);
    }

    private static void DrawChances(Rectangle rect, CircuitGrid.ColumnReadout readout)
    {
        // Slots stay under this column's gate: 00, 01, 10, 11. Empty slots stay dark.
        double[] chances = [readout.P00, readout.P01, readout.P10, readout.P11];
        string[] names = ["00", "01", "10", "11"];
        int label = rect.Width >= 64 ? 11 : 0;
        float gap = 2f;
        float barW = (rect.Width - gap * 3f) / 4f;
        float barArea = rect.Height - label - 2;
        for (int i = 0; i < 4; i++)
        {
            float x = rect.X + i * (barW + gap);
            Raylib.DrawRectangle((int)x, (int)rect.Y, Math.Max(1, (int)barW), (int)barArea, new Color(28, 32, 44, 255));
            float h = (float)chances[i] * barArea;
            if (h >= 1.5f)
            {
                Color fill = i is 0 or 3 ? Palette.Amp0 : Palette.Amp1;
                Raylib.DrawRectangle((int)x, (int)(rect.Y + barArea - h), Math.Max(1, (int)barW), (int)h, fill);
            }

            if (label > 0)
            {
                int tw = UiType.Width(names[i], label);
                UiType.Draw(names[i], (int)(x + (barW - tw) * 0.5f), (int)(rect.Y + barArea + 1), label, Palette.Dim);
            }
        }
    }

    private void DrawButton(Rectangle rect, string label, bool selected)
    {
        Color fill = selected ? new Color(36, 64, 58, 255) : new Color(32, 40, 56, 255);
        Raylib.DrawRectangleRec(rect, fill);
        Raylib.DrawRectangleLinesEx(rect, 1, Palette.Accent);
        int size = rect.Width < 48 ? 14 : 16;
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
