using System.Numerics;
using Complex = Quantum.Amplitudes.Complex;
using Quantum.Circuit;
using Raylib_cs;

namespace Quantum.Render;

/// <summary>
/// Rows and columns. Gates and spheres appear only where they are dropped.
/// </summary>
internal sealed class CircuitPanel
{
    private enum DragKind
    {
        None,
        H,
        X,
        Cnot,
        Sphere,
        Live,
        OnOff,
        Amps,
    }

    private const float TipDelay = 0.5f;

    private readonly CircuitGrid _grid;
    private readonly bool _forceTip;
    private readonly List<AmpDraw> _ampDraws = [];

    private sealed class AmpDraw
    {
        public int Wire;
        public int Column;
        public Complex[] Values = [];
        public int Columns;
        public int Rows;
        public Rectangle[,] Cells = new Rectangle[0, 0];
        public int AxisSize;
    }
    private Rectangle _band;
    private Rectangle _btnCircuit;
    private Rectangle _btnClear;
    private Rectangle _palH;
    private Rectangle _palX;
    private Rectangle _palCx;
    private Rectangle _palSphere;
    private Rectangle _palLive;
    private Rectangle _palOn;
    private Rectangle _palAmps;
    private Rectangle _btnRow;
    private Rectangle _btnRowRemove;
    private Rectangle _btnCol;
    private Rectangle _btnColRemove;
    private Rectangle[,] _cells = new Rectangle[2, 4];
    private Rectangle[] _starts = new Rectangle[2];
    private DragKind _drag;
    private Vector2 _uiMouse;
    private string? _hoverKey;
    private float _hoverTime;
    private bool _tipHidden;
    private string? _tip;
    private Rectangle _tipAnchor;

    public CircuitPanel(CircuitGrid grid)
    {
        _grid = grid;
        _forceTip = string.Equals(
            Environment.GetEnvironmentVariable("QUANTUM_HOVER"),
            "gate",
            StringComparison.OrdinalIgnoreCase);
    }

    public bool Open => _grid.Open;

    public bool GridShown => _grid.GridShown;

    public bool Tidy => _grid.ChromeHidden;

    public bool WantsMouse { get; private set; }

    public void Update(Vector2 uiMouse, float deltaTime)
    {
        _uiMouse = uiMouse;
        WantsMouse = false;
        if (!_grid.GridShown)
        {
            _drag = DragKind.None;
            _tip = null;
            return;
        }

        Layout(UiFrame.Measure(Math.Max(1, _grid.WireCount)));
        bool pressed = Raylib.IsMouseButtonPressed(MouseButton.Left);
        bool released = Raylib.IsMouseButtonReleased(MouseButton.Left);
        TrackTip(deltaTime, pressed);

        if (_drag != DragKind.None)
        {
            WantsMouse = true;
            if (released && HitCell(uiMouse, out int wire, out int column))
            {
                CircuitGrid.Drop drop = _drag switch
                {
                    DragKind.X => CircuitGrid.Drop.X,
                    DragKind.Cnot => CircuitGrid.Drop.Cnot,
                    DragKind.Sphere => CircuitGrid.Drop.Sphere,
                    DragKind.Live => CircuitGrid.Drop.Live,
                    DragKind.OnOff => CircuitGrid.Drop.OnOff,
                    DragKind.Amps => CircuitGrid.Drop.Amps,
                    _ => CircuitGrid.Drop.H,
                };
                _grid.DropOn(wire, column, drop);
            }

            if (released)
            {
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

        if (Contains(_palSphere, uiMouse))
        {
            BeginDrag(DragKind.Sphere);
            return;
        }

        if (Contains(_palLive, uiMouse))
        {
            BeginDrag(DragKind.Live);
            return;
        }

        if (Contains(_palOn, uiMouse))
        {
            BeginDrag(DragKind.OnOff);
            return;
        }

        if (Contains(_palAmps, uiMouse))
        {
            BeginDrag(DragKind.Amps);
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

        if (Contains(_btnRow, uiMouse))
        {
            WantsMouse = true;
            _grid.AddWire();
            return;
        }

        if (Contains(_btnRowRemove, uiMouse))
        {
            WantsMouse = true;
            _grid.RemoveWire();
            return;
        }

        if (Contains(_btnCol, uiMouse))
        {
            WantsMouse = true;
            _grid.AddColumn();
            return;
        }

        if (Contains(_btnColRemove, uiMouse))
        {
            WantsMouse = true;
            _grid.RemoveColumn();
            return;
        }

        for (int wire = 0; wire < _grid.WireCount; wire++)
        {
            if (Contains(_starts[wire], uiMouse))
            {
                WantsMouse = true;
                _grid.CycleInitial(wire);
                return;
            }
        }

        if (HitCell(uiMouse, out int hitWire, out int hitColumn))
        {
            WantsMouse = true;
            _grid.ClearCell(hitWire, hitColumn);
        }
    }

    public void Draw()
    {
        if (!_grid.GridShown)
        {
            return;
        }

        UiFrame.Metrics frame = UiFrame.Measure(Math.Max(1, _grid.WireCount));
        Layout(frame);
        bool compact = _band.Height < 240;
        int bodySize = compact ? 13 : 15;

        Raylib.DrawRectangleRec(_band, Palette.Panel);
        Raylib.DrawRectangleLinesEx(_band, 1, Palette.Grid);
        DrawButton(_btnCircuit, "Circuit", true);
        DrawButton(_btnClear, "Clear", false);
        DrawButton(_palH, "H", false);
        DrawButton(_palX, "X", false);
        DrawButton(_palCx, "CX", false);
        DrawButton(_palSphere, "Sphere", false);
        DrawButton(_palLive, "Live", false);
        DrawButton(_palOn, "On/Off", false);
        DrawButton(_palAmps, "Amps", false);
        DrawButton(_btnRow, "+row", false);
        DrawButton(_btnRowRemove, "-row", false, _grid.WireCount > 1);
        DrawButton(_btnCol, "+col", false);
        DrawButton(_btnColRemove, "-col", false, _grid.ColumnCount > 1);

        for (int wire = 0; wire < _grid.WireCount; wire++)
        {
            Rectangle sample = _cells[wire, 0];
            UiType.Draw($"q{wire}", (int)_band.X + 8, (int)sample.Y + 6, bodySize, Palette.Dim);
            DrawButton(_starts[wire], CircuitGrid.StartLabel(_grid.Initial(wire)), false);
            for (int column = 0; column < _grid.ColumnCount; column++)
            {
                if (AmpCover(wire, column, out _, out _))
                {
                    continue;
                }

                DrawCell(
                    _cells[wire, column],
                    _grid.Cell(wire, column),
                    _grid.Chances(wire, column),
                    _grid.OnChance(wire, column));
            }
        }

        foreach (AmpDraw block in _ampDraws)
        {
            DrawAmplitudeMatrix(block);
        }

        if (_drag != DragKind.None)
        {
            string label = _drag switch
            {
                DragKind.X => "X",
                DragKind.Cnot => "CX",
                DragKind.Sphere => "Sphere",
                DragKind.Live => "Live",
                DragKind.OnOff => "On/Off",
                DragKind.Amps => "Amps",
                _ => "H",
            };
            DrawButton(new Rectangle(_uiMouse.X - 22, _uiMouse.Y - 14, 64, 28), label, true);
        }

        DrawTip(frame);
        if (_forceTip)
        {
            NotePointer(_cells[0, 0]);
        }
    }

    private void BeginDrag(DragKind kind)
    {
        WantsMouse = true;
        _drag = kind;
    }

    private void TrackTip(float deltaTime, bool pressed)
    {
        (string Key, Rectangle Rect, string Text)? hit = Hovered();
        if (_forceTip && hit is null)
        {
            hit = FirstPlaced();
        }

        if (hit is null)
        {
            _hoverKey = null;
            _hoverTime = 0f;
            _tip = null;
            _tipHidden = false;
            return;
        }

        if (hit.Value.Key != _hoverKey)
        {
            _hoverKey = hit.Value.Key;
            _hoverTime = 0f;
            _tip = null;
            _tipHidden = false;
        }

        _tipAnchor = hit.Value.Rect;
        if (pressed && !_forceTip)
        {
            _tip = null;
            _tipHidden = true;
            return;
        }

        if (_tipHidden)
        {
            return;
        }

        _hoverTime += deltaTime;
        if (_hoverTime >= TipDelay || _forceTip)
        {
            _tip = hit.Value.Text;
        }
    }

    private (string Key, Rectangle Rect, string Text)? FirstPlaced()
    {
        for (int wire = 0; wire < _grid.WireCount; wire++)
        {
            for (int column = 0; column < _grid.ColumnCount; column++)
            {
                if (_grid.Cell(wire, column) != CircuitGrid.Op.Empty)
                {
                    return ($"cell-{wire}-{column}", _cells[wire, column], Tip(_grid.Cell(wire, column), wire));
                }
            }
        }

        return null;
    }

    private (string Key, Rectangle Rect, string Text)? Hovered()
    {
        (string Key, Rectangle Rect, string Text)[] tools =
        [
            ("h", _palH, "Hadamard. Drag it onto a cell. Sure 0 becomes a fair mix."),
            ("x", _palX, "Pauli-X. Drag it onto a cell. Sure 0 and sure 1 trade places."),
            ("cx", _palCx, "CNOT. The cell you drop on is the control. The next row is the target."),
            ("sphere", _palSphere, "Bloch sphere. Drop it on a cell to draw that wire's state there."),
            ("live", _palLive, "Live state. Drop it on a cell to draw the probabilities of the state so far."),
            ("on", _palOn, "On or Off. Drop it on a wire to show whether that wire would be on. It does not collapse later columns."),
            ("amps", _palAmps, "Amplitude matrix. Drop it on a cell. The drawing fills the block of cells from there, across the wires."),
            ("row", _btnRow, "Add a wire. The new row starts as sure 0."),
            ("row-remove", _btnRowRemove, "Remove the last wire. The last remaining row stays."),
            ("col", _btnCol, "Add a column on the right."),
            ("col-remove", _btnColRemove, "Remove the last column. The last remaining column stays."),
        ];
        foreach ((string key, Rectangle rect, string text) in tools)
        {
            if (Contains(rect, _uiMouse))
            {
                return (key, rect, text);
            }
        }

        for (int wire = 0; wire < _grid.WireCount; wire++)
        {
            if (Contains(_starts[wire], _uiMouse))
            {
                return ($"start-{wire}", _starts[wire], "Starting state of this wire. Click to cycle |0>, |1>, |+>, and |->.");
            }

            for (int column = 0; column < _grid.ColumnCount; column++)
            {
                if (AmpCover(wire, column, out int originWire, out int originColumn) &&
                    Contains(_cells[wire, column], _uiMouse) &&
                    _grid.AmplitudesAt(originWire, originColumn) is { } covered)
                {
                    return ($"amps-{originWire}-{originColumn}", AmpRect(originWire, originColumn), CircuitGrid.FormatAmplitudes(covered));
                }

                CircuitGrid.Op op = _grid.Cell(wire, column);
                if (op != CircuitGrid.Op.Empty && Contains(_cells[wire, column], _uiMouse))
                {
                    string text = op switch
                    {
                        CircuitGrid.Op.Live => _grid.ChanceTip(wire, column),
                        CircuitGrid.Op.OnOff => CircuitGrid.OnOffTip(_grid.OnChance(wire, column) ?? 0),
                        _ => Tip(op, wire),
                    };
                    return ($"cell-{wire}-{column}", _cells[wire, column], text);
                }
            }
        }

        return null;
    }

    private static string Tip(CircuitGrid.Op op, int wire) => op switch
    {
        CircuitGrid.Op.H => "Hadamard on this wire. A sure 0 becomes a fair mix, and the arrow lies on the equator.",
        CircuitGrid.Op.X => "Pauli-X on this wire. Sure 0 and sure 1 trade places.",
        CircuitGrid.Op.Control => "CNOT control. When this wire is 1, the next wire flips.",
        CircuitGrid.Op.Target => "CNOT target. It flips when the control wire is 1.",
        CircuitGrid.Op.Sphere => $"Bloch sphere for q{wire} after the gates to the left. Click the cell to clear it.",
        _ => "",
    };

    private void DrawTip(UiFrame.Metrics frame)
    {
        if (string.IsNullOrEmpty(_tip))
        {
            return;
        }

        const int size = 26;
        int maxText = 460;
        List<string> lines = UiType.Wrap(_tip, size, maxText, UiFace.Regular);
        int textW = 0;
        foreach (string line in lines)
        {
            textW = Math.Max(textW, UiType.Width(line, size, UiFace.Regular));
        }

        int boxW = textW + 28;
        int boxH = 20 + lines.Count * (size + 6);
        int x = (int)_uiMouse.X + 22;
        int y = (int)_uiMouse.Y - boxH / 2;
        if (x + boxW > frame.Width - 8)
        {
            x = Math.Max(8, (int)_uiMouse.X - boxW - 14);
        }

        if (y < 8)
        {
            y = 8;
        }

        if (y + boxH > frame.Height - 8)
        {
            y = Math.Max(8, frame.Height - boxH - 8);
        }

        Raylib.DrawRectangle(x, y, boxW, boxH, Palette.Tooltip);
        Raylib.DrawRectangleLines(x, y, boxW, boxH, Palette.State);
        int lineY = y + 10;
        foreach (string line in lines)
        {
            UiType.Draw(line, x + 14, lineY, size, Palette.Body, UiFace.Regular);
            lineY += size + 6;
        }
    }

    private static void NotePointer(Rectangle cell)
    {
        int sw = Math.Max(1, Raylib.GetScreenWidth());
        int sh = Math.Max(1, Raylib.GetScreenHeight());
        float sx = (cell.X + cell.Width * 0.5f) / Math.Max(1, UiCanvas.DesignWidth) * sw;
        float sy = (cell.Y + cell.Height * 0.5f) / Math.Max(1, UiCanvas.DesignHeight) * sh;
        File.WriteAllText("/tmp/quantum-hover-at.txt", $"{sx.ToString(System.Globalization.CultureInfo.InvariantCulture)} {sy.ToString(System.Globalization.CultureInfo.InvariantCulture)}");
    }

    private void Layout(UiFrame.Metrics frame)
    {
        float right = _grid.ChromeHidden ? frame.Width - frame.Margin : frame.Live.X - 12;
        float bottom = _grid.ChromeHidden ? frame.Height - frame.Margin : frame.Height - frame.Bottom - 8;
        float top = frame.Tweak.Y;
        if (bottom - top < 180)
        {
            top = Math.Max(8, bottom - 220);
        }

        float maxWidth = Math.Max(280, right - frame.Margin);
        _band = new Rectangle(frame.Margin, top, maxWidth, bottom - top);
        EnsureCells();

        int x = (int)_band.X + 10;
        int y = (int)_band.Y + 8;
        bool compact = _band.Height < 240;
        int btnH = compact ? 22 : 26;
        int gap = 6;
        int btnW = compact ? 64 : 78;
        _btnCircuit = new Rectangle(x, y, btnW, btnH);
        _btnClear = new Rectangle(x + btnW + gap, y, btnW, btnH);
        int palX = (int)_btnClear.X + btnW + gap * 2;
        int palW = compact ? 36 : 44;
        _palH = new Rectangle(palX, y, palW, btnH);
        _palX = new Rectangle(palX + palW + gap, y, palW, btnH);
        _palCx = new Rectangle(palX + (palW + gap) * 2, y, palW + 8, btnH);
        _palSphere = new Rectangle((int)_palCx.X + palW + 8 + gap, y, compact ? 58 : 72, btnH);
        _palLive = new Rectangle((int)_palSphere.X + (int)_palSphere.Width + gap, y, compact ? 52 : 64, btnH);
        _palOn = new Rectangle((int)_palLive.X + (int)_palLive.Width + gap, y, compact ? 62 : 78, btnH);
        _palAmps = new Rectangle((int)_palOn.X + (int)_palOn.Width + gap, y, compact ? 52 : 68, btnH);
        int growW = compact ? 48 : 58;
        _btnRow = new Rectangle((int)_palAmps.X + (int)_palAmps.Width + gap, y, growW, btnH);
        _btnRowRemove = new Rectangle((int)_btnRow.X + growW + gap, y, growW, btnH);
        _btnCol = new Rectangle((int)_btnRowRemove.X + growW + gap, y, growW, btnH);
        _btnColRemove = new Rectangle((int)_btnCol.X + growW + gap, y, growW, btnH);

        int labelW = 28;
        int stateW = compact ? 40 : 48;
        int gridTop = y + btnH + 12;
        int gridBottom = (int)_band.Y + (int)_band.Height - 10;
        int availableH = Math.Max(36, gridBottom - gridTop);
        int colGap = 8;
        int rowGap = 8;
        int columnCount = Math.Max(1, _grid.ColumnCount);
        int wires = Math.Max(1, _grid.WireCount);
        int cell = Math.Max(18, (availableH - rowGap * (wires - 1)) / wires);
        int innerMax = Math.Max(cell, (int)maxWidth - 20 - labelW - stateW - 8);
        int widthFit = Math.Max(18, (innerMax - colGap * (columnCount - 1)) / columnCount);
        if (cell > widthFit)
        {
            cell = widthFit;
        }
        int originX = x + labelW + stateW + 8;
        int strideX = cell + colGap;
        int strideY = cell + rowGap;
        var colX = new float[_grid.ColumnCount];
        for (int column = 0; column < _grid.ColumnCount; column++)
        {
            colX[column] = originX + column * strideX;
        }

        const int axisSize = 13;
        _ampDraws.Clear();
        for (int wire = 0; wire < _grid.WireCount; wire++)
        {
            for (int column = 0; column < _grid.ColumnCount; column++)
            {
                if (_grid.Cell(wire, column) != CircuitGrid.Op.Amps ||
                    _grid.AmplitudesAt(wire, column) is not { Length: > 0 } amplitudes)
                {
                    continue;
                }

                (int columns, int rows) = CircuitGrid.AmpSpan(_grid.WireCount);
                columns = Math.Min(columns, _grid.ColumnCount - column);
                rows = Math.Min(rows, _grid.WireCount - wire);
                (_, int dataRows) = CircuitGrid.MatrixShape(amplitudes.Length);
                int rowBits = dataRows <= 1 ? 0 : (int)Math.Log2(dataRows);
                int side = 0;
                if (rows > 1)
                {
                    for (int row = 0; row < rows; row++)
                    {
                        side = Math.Max(side, UiType.Width(CircuitGrid.AxisLabel(row, rowBits), axisSize, UiFace.Regular) + 10);
                    }
                }

                int next = column + columns;
                if (side > 0 && next < _grid.ColumnCount)
                {
                    float matrixRight = colX[column] + columns * cell + (columns - 1) * colGap;
                    float need = matrixRight + side + colGap;
                    if (colX[next] < need)
                    {
                        float delta = need - colX[next];
                        for (int shiftColumn = next; shiftColumn < _grid.ColumnCount; shiftColumn++)
                        {
                            colX[shiftColumn] += delta;
                        }
                    }
                }

                var block = new AmpDraw
                {
                    Wire = wire,
                    Column = column,
                    Values = amplitudes,
                    Columns = columns,
                    Rows = rows,
                    Cells = new Rectangle[rows, columns],
                    AxisSize = axisSize,
                };
                _ampDraws.Add(block);
            }
        }

        for (int wire = 0; wire < _grid.WireCount; wire++)
        {
            int cellY = gridTop + wire * strideY;
            _starts[wire] = new Rectangle(x + labelW, cellY, stateW, cell);
            for (int column = 0; column < _grid.ColumnCount; column++)
            {
                _cells[wire, column] = new Rectangle(colX[column], cellY, cell, cell);
            }
        }

        float contentBottom = gridTop + _grid.WireCount * strideY - rowGap;
        foreach (AmpDraw block in _ampDraws)
        {
            for (int row = 0; row < block.Rows; row++)
            {
                for (int column = 0; column < block.Columns; column++)
                {
                    block.Cells[row, column] = _cells[block.Wire + row, block.Column + column];
                }
            }

            if (block.Columns > 1)
            {
                Rectangle lowest = block.Cells[block.Rows - 1, 0];
                contentBottom = Math.Max(contentBottom, lowest.Y + lowest.Height + 4 + block.AxisSize);
            }
        }

        float contentRight = _btnColRemove.X + _btnColRemove.Width;
        for (int wire = 0; wire < _grid.WireCount; wire++)
        {
            for (int column = 0; column < _grid.ColumnCount; column++)
            {
                Rectangle rect = _cells[wire, column];
                contentRight = Math.Max(contentRight, rect.X + rect.Width);
            }
        }

        foreach (AmpDraw block in _ampDraws)
        {
            if (block.Rows > 1 && block.Columns > 0)
            {
                Rectangle edge = block.Cells[0, block.Columns - 1];
                int rowBits = 0;
                (_, int dataRows) = CircuitGrid.MatrixShape(block.Values.Length);
                if (dataRows > 1)
                {
                    rowBits = (int)Math.Log2(dataRows);
                }

                int side = 0;
                for (int row = 0; row < block.Rows; row++)
                {
                    side = Math.Max(side, UiType.Width(CircuitGrid.AxisLabel(row, rowBits), block.AxisSize, UiFace.Regular) + 10);
                }

                contentRight = Math.Max(contentRight, edge.X + edge.Width + side);
            }
        }

        float fitted = Math.Max(contentRight + 10 - _band.X, _btnColRemove.X + _btnColRemove.Width + 10 - _band.X);
        _band.Width = Math.Min(maxWidth, Math.Max(280, fitted));

        int limit = (int)_band.Y + (int)_band.Height - 10;
        int overflow = (int)Math.Ceiling(contentBottom - limit);
        if (overflow > 0)
        {
            float shift = Math.Min(overflow, Math.Max(0, _band.Y - 8));
            if (shift > 0)
            {
                GrowPanelUp(shift);
            }
        }
    }

    private void GrowPanelUp(float shift)
    {
        _band.Y -= shift;
        _band.Height += shift;
        Nudge(ref _btnCircuit);
        Nudge(ref _btnClear);
        Nudge(ref _palH);
        Nudge(ref _palX);
        Nudge(ref _palCx);
        Nudge(ref _palSphere);
        Nudge(ref _palLive);
        Nudge(ref _palOn);
        Nudge(ref _palAmps);
        Nudge(ref _btnRow);
        Nudge(ref _btnRowRemove);
        Nudge(ref _btnCol);
        Nudge(ref _btnColRemove);
        for (int wire = 0; wire < _starts.Length; wire++)
        {
            Nudge(ref _starts[wire]);
        }

        for (int wire = 0; wire < _cells.GetLength(0); wire++)
        {
            for (int column = 0; column < _cells.GetLength(1); column++)
            {
                Nudge(ref _cells[wire, column]);
            }
        }

        foreach (AmpDraw block in _ampDraws)
        {
            for (int row = 0; row < block.Rows; row++)
            {
                for (int column = 0; column < block.Columns; column++)
                {
                    Nudge(ref block.Cells[row, column]);
                }
            }
        }

        void Nudge(ref Rectangle rect)
        {
            rect.Y -= shift;
        }
    }

    private void EnsureCells()
    {
        if (_cells.GetLength(0) == _grid.WireCount && _cells.GetLength(1) == _grid.ColumnCount)
        {
            return;
        }

        _cells = new Rectangle[_grid.WireCount, _grid.ColumnCount];
        _starts = new Rectangle[_grid.WireCount];
    }

    private bool AmpCover(int wire, int column, out int originWire, out int originColumn)
    {
        foreach (AmpDraw block in _ampDraws)
        {
            if (wire >= block.Wire &&
                wire < block.Wire + block.Rows &&
                column >= block.Column &&
                column < block.Column + block.Columns &&
                wire < _grid.WireCount &&
                column < _grid.ColumnCount)
            {
                originWire = block.Wire;
                originColumn = block.Column;
                return true;
            }
        }

        originWire = -1;
        originColumn = -1;
        return false;
    }

    private Rectangle AmpRect(int wire, int column)
    {
        foreach (AmpDraw block in _ampDraws)
        {
            if (block.Wire == wire && block.Column == column && block.Rows > 0 && block.Columns > 0)
            {
                Rectangle origin = block.Cells[0, 0];
                Rectangle far = block.Cells[block.Rows - 1, block.Columns - 1];
                return new Rectangle(origin.X, origin.Y, far.X + far.Width - origin.X, far.Y + far.Height - origin.Y);
            }
        }

        return _cells[wire, column];
    }

    private bool HitCell(Vector2 point, out int wire, out int column)
    {
        for (wire = 0; wire < _grid.WireCount; wire++)
        {
            for (column = 0; column < _grid.ColumnCount; column++)
            {
                if (Contains(_cells[wire, column], point))
                {
                    return true;
                }
            }
        }

        wire = -1;
        column = -1;
        return false;
    }

    private static void DrawCell(
        Rectangle rect,
        CircuitGrid.Op op,
        double[]? chances,
        double? onChance)
    {
        if (op == CircuitGrid.Op.OnOff && onChance is double chance)
        {
            DrawOnOff(rect, chance);
            return;
        }

        bool filled = op != CircuitGrid.Op.Empty;
        Raylib.DrawRectangleRec(rect, filled ? new Color(32, 44, 62, 255) : new Color(22, 26, 36, 255));
        Raylib.DrawRectangleLinesEx(rect, 1, filled ? Palette.Accent : Palette.Grid);
        if (op == CircuitGrid.Op.Live && chances is { Length: > 0 })
        {
            DrawChanceBoxes(rect, chances);
            return;
        }

        if (op == CircuitGrid.Op.Empty)
        {
            return;
        }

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
            case CircuitGrid.Op.Sphere:
                Raylib.DrawCircleLines(cx, cy, radius * 1.6f, Palette.SphereWire);
                Raylib.DrawCircle(cx, cy, Math.Max(3f, radius * 0.45f), Palette.StateGlow);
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

    private static void DrawOnOff(Rectangle rect, double chance)
    {
        var paper = new Color(236, 240, 232, 255);
        var ink = new Color(70, 210, 80, 255);
        Raylib.DrawRectangleRec(rect, paper);
        Raylib.DrawRectangleLinesEx(rect, 1, Palette.Accent);
        int fillH = (int)Math.Round(rect.Height * Math.Clamp(chance, 0, 1));
        if (fillH > 0)
        {
            Raylib.DrawRectangle((int)rect.X, (int)(rect.Y + rect.Height - fillH), (int)rect.Width, fillH, ink);
        }

        string word = CircuitGrid.OnOffWord(chance);
        int size = rect.Width < 70 ? 16 : 22;
        int tw = UiType.Width(word, size);
        UiType.Draw(
            word,
            (int)(rect.X + (rect.Width - tw) * 0.5f),
            (int)(rect.Y + (rect.Height - size) * 0.5f),
            size,
            new Color(16, 24, 20, 255));
    }

    private static void DrawAmplitudeMatrix(AmpDraw block)
    {
        (int dataColumns, int dataRows) = CircuitGrid.MatrixShape(block.Values.Length);
        int colBits = dataColumns <= 1 ? 0 : (int)Math.Log2(dataColumns);
        int rowBits = dataRows <= 1 ? 0 : (int)Math.Log2(dataRows);
        var fill = new Color(22, 26, 36, 255);
        var wash = new Color(36, 110, 200, 255);
        var disk = new Color(120, 214, 240, 255);
        for (int row = 0; row < block.Rows; row++)
        {
            for (int column = 0; column < block.Columns; column++)
            {
                Rectangle rect = block.Cells[row, column];
                int index = CircuitGrid.MatrixIndex(row, column, dataColumns, colBits + rowBits);
                Complex value = index < block.Values.Length ? block.Values[index] : Complex.Zero;
                Raylib.DrawRectangleRec(rect, fill);
                double p = value.MagnitudeSquared;
                int fillH = (int)Math.Round(rect.Height * p);
                if (fillH > 0)
                {
                    Raylib.DrawRectangle((int)rect.X, (int)(rect.Y + rect.Height - fillH), (int)rect.Width, fillH, wash);
                }

                float mag = (float)value.Magnitude;
                float radius = mag * Math.Min(rect.Width, rect.Height) * 0.46f;
                int cx = (int)(rect.X + rect.Width * 0.5f);
                int cy = (int)(rect.Y + rect.Height * 0.5f);
                if (radius > 1.5f)
                {
                    Raylib.DrawCircle(cx, cy, radius, disk);
                    Raylib.DrawCircleLines(cx, cy, radius, new Color(20, 40, 60, 255));
                    float reach = Math.Max(radius, rect.Height * 0.2f);
                    Raylib.DrawLine(
                        cx,
                        cy,
                        cx + (int)(value.Real / Math.Max(mag, 1e-6f) * reach),
                        cy - (int)(value.Imaginary / Math.Max(mag, 1e-6f) * reach),
                        new Color(236, 240, 248, 255));
                }

                Raylib.DrawRectangleLinesEx(rect, 1, Palette.Grid);
            }
        }

        if (block.Columns > 1)
        {
            for (int column = 0; column < block.Columns; column++)
            {
                Rectangle rect = block.Cells[block.Rows - 1, column];
                DrawAxisMark(
                    CircuitGrid.AxisLabel(column, colBits),
                    (int)rect.X,
                    (int)(rect.Y + rect.Height + 4),
                    (int)rect.Width,
                    block.AxisSize,
                    centered: true);
            }
        }

        if (block.Rows > 1)
        {
            for (int row = 0; row < block.Rows; row++)
            {
                Rectangle rect = block.Cells[row, block.Columns - 1];
                DrawAxisMark(
                    CircuitGrid.AxisLabel(row, rowBits),
                    (int)(rect.X + rect.Width + 8),
                    (int)(rect.Y + (rect.Height - block.AxisSize) * 0.5f),
                    80,
                    block.AxisSize,
                    centered: false);
            }
        }
    }

    private static void DrawAxisMark(string name, int x, int y, int width, int size, bool centered)
    {
        int tw = UiType.Width(name, size, UiFace.Regular);
        int drawX = centered ? x + Math.Max(0, (width - tw) / 2) : x;
        UiType.Draw(name, drawX, y, size, Palette.Title, UiFace.Regular);
    }

    private static void DrawChanceBoxes(Rectangle rect, double[] chances)
    {
        int n = chances.Length;
        int bits = 0;
        while ((1 << bits) < n)
        {
            bits++;
        }

        int pad = 8;
        int labelSize = rect.Width / n < 28 ? 11 : 13;
        int labelH = labelSize + 4;
        float innerW = Math.Max(4f, rect.Width - pad * 2);
        float innerH = Math.Max(4f, rect.Height - pad * 2 - labelH);
        float gap = n > 1 ? 4f : 0f;
        float bw = (innerW - gap * (n - 1)) / n;
        for (int i = 0; i < n; i++)
        {
            float x = rect.X + pad + i * (bw + gap);
            float trackY = rect.Y + pad;
            Raylib.DrawRectangle((int)x, (int)trackY, Math.Max(1, (int)bw), (int)innerH, new Color(40, 46, 60, 255));
            float h = (float)chances[i] * innerH;
            if (h > 1f)
            {
                Color fill = (i & 1) == 0 ? Palette.Amp0 : Palette.Amp1;
                Raylib.DrawRectangle((int)x, (int)(trackY + innerH - h), Math.Max(1, (int)bw), (int)h, fill);
            }

            string name = Convert.ToString(i, 2).PadLeft(Math.Max(1, bits), '0');
            int tw = UiType.Width(name, labelSize, UiFace.Regular);
            UiType.Draw(
                name,
                (int)(x + (bw - tw) * 0.5f),
                (int)(rect.Y + rect.Height - pad - labelSize + 2),
                labelSize,
                Palette.Dim,
                UiFace.Regular);
        }
    }

    private static void DrawButton(Rectangle rect, string label, bool selected, bool enabled = true)
    {
        Color fill = !enabled
            ? new Color(24, 28, 36, 255)
            : selected ? new Color(36, 64, 58, 255) : new Color(32, 40, 56, 255);
        Color ink = enabled ? Palette.Accent : Palette.Dim;
        Raylib.DrawRectangleRec(rect, fill);
        Raylib.DrawRectangleLinesEx(rect, 1, ink);
        int size = rect.Width < 48 ? 14 : 16;
        int tw = UiType.Width(label, size);
        UiType.Draw(
            label,
            (int)(rect.X + (rect.Width - tw) * 0.5f),
            (int)(rect.Y + Math.Max(2, (rect.Height - size) * 0.5f)),
            size,
            enabled ? Palette.Title : Palette.Dim);
    }

    private static bool Contains(Rectangle rect, Vector2 point) =>
        point.X >= rect.X && point.X <= rect.X + rect.Width &&
        point.Y >= rect.Y && point.Y <= rect.Y + rect.Height;
}
