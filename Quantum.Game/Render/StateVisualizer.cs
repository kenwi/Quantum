using System.Numerics;
using Complex = Quantum.Amplitudes.Complex;
using Quantum.Circuit;
using Quantum.State;
using Raylib_cs;

namespace Quantum.Render;

/// <summary>
/// Turns <see cref="SceneState"/> into 3D geometry. Layout scales with qubit count;
/// Bloch spheres and amplitude columns are always derived from live amplitudes.
/// Hover picking uses raylib mouse rays (game-owned UI; no ImGui).
/// </summary>
public sealed class StateVisualizer
{
    private float _orbitYaw = 38f;
    private float _orbitPitch = 28f;
    private float _orbitDistance = 10.2f;
    private float _distanceNudge;
    private string? _hoverKey;
    private float _hoverTime;
    private bool _hoverHidden;
    private bool _autoOrbit = true;
    private bool _flying;
    private Vector3 _flyPos;
    private float _flyYaw;
    private float _flyPitch;
    private Camera3D _camera;
    private HoverTarget? _hover;
    private readonly List<(Vector3 World, string Badge)> _badgeLabels = [];
    private readonly List<(Vector3 World, string Text, int Wire, int Outcome)> _ketWorld = [];
    private readonly List<(Vector3 World, string Text)> _jointLabels = [];
    private readonly List<(Vector3 Center, float ScreenRadius)> _centerDots = [];
    private readonly List<KetAnchor> _ketAnchors = [];

    public readonly record struct KetAnchor(Vector2 Screen, string Text, int Wire, int Outcome);

    public IReadOnlyList<KetAnchor> KetAnchors => _ketAnchors;

    /// <summary>When set (enum name), pick that kind for demos/screenshots without moving the mouse.</summary>
    public string? ForceHoverKind { get; set; }

    public HoverTarget? Hover => _hover;

    public bool Flying => _flying;

    public string CameraModeName => _flying ? "Flying" : "Orbit";

    public void Update(float deltaTime, SceneState scene)
    {
        int circuitColumns = scene.CircuitColumnCount;
        Vector3 focus = new(0f, 1.1f, 0f);
        bool shift = Raylib.IsKeyDown(KeyboardKey.LeftShift) || Raylib.IsKeyDown(KeyboardKey.RightShift);
        if (Raylib.IsKeyPressed(KeyboardKey.Tab) &&
            !shift &&
            !TextField.Focused &&
            scene.ShowHud &&
            !scene.ShowHelp &&
            !scene.ShowEli5)
        {
            if (_flying)
            {
                LeaveFlying(focus, RestDistance(scene));
            }
            else
            {
                EnterFlying(focus);
            }
        }

        if (_flying)
        {
            Fly(deltaTime);
        }
        else
        {
            UpdateOrbit(deltaTime, scene, focus, circuitColumns, shift);
        }

        List<HoverTarget> targets = scene.CircuitColumnCount > 0
            ? CircuitTargets(scene)
            : HoverCatalog.Build(scene, QubitLayout.SphereRadius, QubitLayout.SlotSpacing);
        if (!scene.ShowHud && string.IsNullOrWhiteSpace(ForceHoverKind))
        {
            // Clean 3D: no hover glow or tip picking.
            _hover = null;
        }
        else if (!string.IsNullOrWhiteSpace(ForceHoverKind) &&
            Enum.TryParse(ForceHoverKind, ignoreCase: true, out HoverKind forced))
        {
            _hover = null;
            foreach (HoverTarget target in targets)
            {
                if (target.Kind == forced)
                {
                    _hover = target;
                    break;
                }
            }
        }
        else
        {
            HoverTarget? picked = Pick(targets, _camera);
            if (scene.CircuitColumnCount > 0)
            {
                _hover = HoldCircuitTip(picked, deltaTime);
            }
            else
            {
                _hover = picked;
            }
        }

        if (!string.IsNullOrWhiteSpace(ForceHoverKind) && _hover is { } shown)
        {
            Vector2 screen = Raylib.GetWorldToScreen(shown.Center, _camera);
            File.WriteAllText(
                "/tmp/quantum-hover-at.txt",
                $"{screen.X.ToString(System.Globalization.CultureInfo.InvariantCulture)} {screen.Y.ToString(System.Globalization.CultureInfo.InvariantCulture)}");
        }
    }

    private void UpdateOrbit(float deltaTime, SceneState scene, Vector3 focus, int circuitColumns, bool shift)
    {
        // Keep the view steady while reading a tooltip.
        if (_autoOrbit && _hover is null)
        {
            if (circuitColumns > 0)
            {
                // Hold the usual three-quarter angle so both wires stay visible in depth.
                float yawDelta = 38f - _orbitYaw;
                _orbitYaw += yawDelta * (1f - MathF.Exp(-3f * deltaTime));
            }
            else
            {
                _orbitYaw += deltaTime * 12f;
                if (_orbitYaw >= 360f)
                {
                    _orbitYaw -= 360f;
                }
            }
        }

        // Extra distance when a second sphere would otherwise crop the arrow and the column.
        // The circuit grid is wider, so the same orbit sits farther back.
        float targetDistance = RestDistance(scene) + _distanceNudge;
        _orbitDistance = Lerp(_orbitDistance, targetDistance, 1f - MathF.Exp(-3f * deltaTime));

        if (Raylib.IsKeyDown(KeyboardKey.Left))
        {
            _autoOrbit = false;
            _orbitYaw -= deltaTime * 60f;
        }

        if (Raylib.IsKeyDown(KeyboardKey.Right))
        {
            _autoOrbit = false;
            _orbitYaw += deltaTime * 60f;
        }

        bool up = Raylib.IsKeyDown(KeyboardKey.Up);
        bool down = Raylib.IsKeyDown(KeyboardKey.Down);
        if (shift && (up || down))
        {
            float step = deltaTime * 14f;
            _distanceNudge = Math.Clamp(_distanceNudge + (down ? step : -step), -18f, 48f);
        }
        else if (up)
        {
            _autoOrbit = false;
            _orbitPitch = Math.Clamp(_orbitPitch - deltaTime * 40f, 8f, 80f);
        }
        else if (down)
        {
            _autoOrbit = false;
            _orbitPitch = Math.Clamp(_orbitPitch + deltaTime * 40f, 8f, 80f);
        }

        if (Raylib.IsKeyPressed(KeyboardKey.O))
        {
            _autoOrbit = !_autoOrbit;
        }

        _camera = new Camera3D
        {
            Position = OrbitPosition(focus, _orbitDistance, _orbitYaw, _orbitPitch),
            Target = focus,
            Up = Vector3.UnitY,
            FovY = 42f,
            Projection = CameraProjection.Perspective,
        };
    }

    private void EnterFlying(Vector3 focus)
    {
        _flyPos = OrbitPosition(focus, _orbitDistance, _orbitYaw, _orbitPitch);
        _flyYaw = _orbitYaw;
        _flyPitch = _orbitPitch;
        _flying = true;
        _autoOrbit = false;
        AimFlying();
    }

    private void LeaveFlying(Vector3 focus, float restDistance)
    {
        Vector3 offset = _flyPos - focus;
        float distance = MathF.Max(2f, offset.Length());
        _orbitYaw = _flyYaw;
        _orbitPitch = Math.Clamp(_flyPitch, 8f, 80f);
        _orbitDistance = distance;
        _distanceNudge = Math.Clamp(distance - restDistance, -18f, 48f);
        _flying = false;
        _autoOrbit = false;
    }

    private void Fly(float deltaTime)
    {
        if (Raylib.IsKeyDown(KeyboardKey.Left))
        {
            _flyYaw -= deltaTime * 60f;
        }

        if (Raylib.IsKeyDown(KeyboardKey.Right))
        {
            _flyYaw += deltaTime * 60f;
        }

        if (Raylib.IsKeyDown(KeyboardKey.Up))
        {
            _flyPitch = Math.Clamp(_flyPitch - deltaTime * 40f, -85f, 85f);
        }
        else if (Raylib.IsKeyDown(KeyboardKey.Down))
        {
            _flyPitch = Math.Clamp(_flyPitch + deltaTime * 40f, -85f, 85f);
        }

        float yaw = _flyYaw * MathF.PI / 180f;
        float pitch = _flyPitch * MathF.PI / 180f;
        float cosPitch = MathF.Cos(pitch);
        Vector3 look = -new Vector3(cosPitch * MathF.Sin(yaw), MathF.Sin(pitch), cosPitch * MathF.Cos(yaw));
        Vector3 right = new(MathF.Cos(yaw), 0f, -MathF.Sin(yaw));
        Vector3 move = Vector3.Zero;
        if (Raylib.IsKeyDown(KeyboardKey.W))
        {
            move += look;
        }

        if (Raylib.IsKeyDown(KeyboardKey.S))
        {
            move -= look;
        }

        if (Raylib.IsKeyDown(KeyboardKey.D))
        {
            move += right;
        }

        if (Raylib.IsKeyDown(KeyboardKey.A))
        {
            move -= right;
        }

        if (move.LengthSquared() > 0.0001f)
        {
            bool shift = Raylib.IsKeyDown(KeyboardKey.LeftShift) || Raylib.IsKeyDown(KeyboardKey.RightShift);
            _flyPos += Vector3.Normalize(move) * deltaTime * (shift ? 28f : 12f);
        }

        AimFlying();
    }

    private void AimFlying()
    {
        float yaw = _flyYaw * MathF.PI / 180f;
        float pitch = _flyPitch * MathF.PI / 180f;
        float cosPitch = MathF.Cos(pitch);
        Vector3 look = -new Vector3(cosPitch * MathF.Sin(yaw), MathF.Sin(pitch), cosPitch * MathF.Cos(yaw));
        _camera = new Camera3D
        {
            Position = _flyPos,
            Target = _flyPos + look,
            Up = Vector3.UnitY,
            FovY = 42f,
            Projection = CameraProjection.Perspective,
        };
    }

    private static float RestDistance(SceneState scene)
    {
        int circuitColumns = scene.CircuitColumnCount;
        return circuitColumns > 0
            ? 26f + Math.Max(0, circuitColumns - 1) * 2.4f + Math.Max(0, scene.CircuitWireCount - 2) * 1.4f
            : 10.2f + Math.Max(0, scene.Qubits.Count - 1) * 3.4f;
    }

    private HoverTarget? HoldCircuitTip(HoverTarget? picked, float deltaTime)
    {
        string? key = picked is { } hit ? $"{hit.Kind}:{hit.Title}:{hit.Center}" : null;
        if (key != _hoverKey)
        {
            _hoverKey = key;
            _hoverTime = 0f;
            _hoverHidden = false;
        }

        if (key is null)
        {
            return null;
        }

        if (Raylib.IsMouseButtonPressed(MouseButton.Left))
        {
            _hoverHidden = true;
            return null;
        }

        if (_hoverHidden)
        {
            return null;
        }

        _hoverTime += deltaTime;
        return _hoverTime >= 0.5f ? picked : null;
    }

    public void Draw(SceneState scene)
    {
        IReadOnlyList<QubitView> qubits = scene.Qubits;
        if (qubits.Count == 0)
        {
            return;
        }

        Raylib.BeginMode3D(_camera);

        Raylib.DrawGrid(24, 1f);
        if (scene.CircuitColumnCount <= 0)
        {
            DrawFloorRing(qubits.Count);
        }

        _badgeLabels.Clear();
        _ketWorld.Clear();
        _jointLabels.Clear();
        _centerDots.Clear();
        if (scene.CircuitColumnCount > 0)
        {
            DrawCircuitMarks(scene);
        }
        else
        {
            float originX = -0.5f * (qubits.Count - 1) * QubitLayout.SlotSpacing;
            for (int i = 0; i < qubits.Count; i++)
            {
                Vector3 slot = new(originX + i * QubitLayout.SlotSpacing, 0f, 0f);
                DrawQubitSlot(qubits[i], slot, i, scene, QubitLayout.SphereRadius);
            }

            if (scene.Joint is { Length: 4 } joint)
            {
                float jointX = originX + (scene.JointWire + 0.5f) * QubitLayout.SlotSpacing;
                DrawJointBars(joint, jointX, scene.PairCounts);
            }
        }

        Raylib.EndMode3D();
        foreach ((Vector3 center, float screenRadius) in _centerDots)
        {
            Vector2 screen = Raylib.GetWorldToScreen(center, _camera);
            Raylib.DrawCircleV(screen, screenRadius, Palette.StateGlow);
            Raylib.DrawCircleLinesV(screen, screenRadius + 2f, Palette.State);
        }
        _ketAnchors.Clear();
        foreach ((Vector3 world, string text, int wire, int outcome) in _ketWorld)
        {
            _ketAnchors.Add(new KetAnchor(Raylib.GetWorldToScreen(world, _camera), text, wire, outcome));
        }

        DrawJointCaptions();

        DrawBadgeLetters(scene);
    }

    private static HoverTarget? Pick(List<HoverTarget> targets, Camera3D camera)
    {
        Ray ray = Raylib.GetScreenToWorldRay(Raylib.GetMousePosition(), camera);
        HoverTarget? best = null;
        float bestDistance = float.MaxValue;
        int bestPriority = int.MinValue;

        foreach (HoverTarget target in targets)
        {
            RayCollision hit = Raylib.GetRayCollisionSphere(ray, target.Center, target.Radius);
            if (!hit.Hit)
            {
                continue;
            }

            // Prefer nearer hits; break ties toward more specific labels (higher Priority).
            if (hit.Distance < bestDistance - 0.02f ||
                (MathF.Abs(hit.Distance - bestDistance) <= 0.02f && target.Priority > bestPriority))
            {
                best = target;
                bestDistance = hit.Distance;
                bestPriority = target.Priority;
            }
        }

        return best;
    }

    private void DrawFloorRing(int qubitCount)
    {
        float radius = 1.8f + Math.Max(0, qubitCount - 1) * 1.2f;
        Color color = IsHover(HoverKind.Grid) ? Palette.Accent : Palette.Grid;
        Raylib.DrawCircle3D(new Vector3(0f, 0.01f, 0f), radius, Vector3.UnitX, 90f, color);
    }

    private static List<HoverTarget> CircuitTargets(SceneState scene)
    {
        var targets = new List<HoverTarget>();
        foreach (CircuitMark mark in scene.CircuitMarks)
        {
            Vector3 slot = CircuitSlot(mark.Wire, mark.Column, scene.CircuitWireCount, scene.CircuitColumnCount);
            if (mark.OnOff)
            {
                Vector3 center = slot + new Vector3(0f, 0.75f, 0f);
                targets.Add(new HoverTarget(
                    HoverKind.OnOff,
                    CircuitGrid.OnOffWord(mark.View.Probability1),
                    mark.Tip,
                    center,
                    0.9f,
                    2));
            }
            else if (mark.Amplitudes is not null)
            {
                Vector3 center = ColumnAnchor(mark.Column, scene.CircuitWireCount, scene.CircuitColumnCount) +
                    new Vector3(0f, 0.8f, 0f);
                targets.Add(new HoverTarget(
                    HoverKind.Amps,
                    "Amplitudes",
                    mark.Tip,
                    center,
                    QubitLayout.SlotSpacing,
                    2));
            }
            else if (mark.Chances is not null)
            {
                Vector3 center = slot + new Vector3(0f, 0.9f, 0f);
                targets.Add(new HoverTarget(
                    HoverKind.LiveState,
                    "Live state",
                    mark.Tip,
                    center,
                    1.2f,
                    2));
            }
            else if (mark.Sphere)
            {
                Vector3 center = slot + new Vector3(0f, QubitLayout.SphereRadius + 0.35f, 0f);
                targets.Add(new HoverTarget(
                    HoverKind.BlochSphere,
                    mark.View.Label,
                    mark.Tip,
                    center,
                    QubitLayout.SphereRadius,
                    2));
            }
            else
            {
                Vector3 center = slot + new Vector3(0f, 0.55f, 0f);
                targets.Add(new HoverTarget(
                    HoverKind.GateChip,
                    mark.Label,
                    mark.Tip,
                    center,
                    0.7f,
                    2));
            }
        }

        return targets;
    }

    private static Vector3 CircuitSlot(int wire, int column, int wires, int columns)
    {
        float spacing = QubitLayout.SlotSpacing;
        float originX = -0.5f * (Math.Max(1, columns) - 1) * spacing;
        float z = (wire - (Math.Max(1, wires) - 1) * 0.5f) * spacing;
        return new Vector3(originX + column * spacing, 0f, z);
    }

    private static Vector3 ColumnAnchor(int column, int wires, int columns)
    {
        Vector3 first = CircuitSlot(0, column, wires, columns);
        Vector3 last = CircuitSlot(Math.Max(0, wires - 1), column, wires, columns);
        return (first + last) * 0.5f;
    }

    private void DrawCircuitMarks(SceneState scene)
    {
        float spacing = QubitLayout.SlotSpacing;
        float span = Math.Max(scene.CircuitColumnCount - 1, scene.CircuitWireCount - 1) * spacing;
        Raylib.DrawCircle3D(new Vector3(0f, 0.01f, 0f), Math.Max(3f, span * 0.55f + spacing), Vector3.UnitX, 90f, Palette.Grid);

        foreach (CircuitMark mark in scene.CircuitMarks)
        {
            Vector3 slot = CircuitSlot(mark.Wire, mark.Column, scene.CircuitWireCount, scene.CircuitColumnCount);
            if (mark.OnOff)
            {
                DrawOnOffBlock(slot, mark.View.Probability1);
            }
            else if (mark.Amplitudes is { } amplitudes)
            {
                DrawAmplitudeBoard(
                    ColumnAnchor(mark.Column, scene.CircuitWireCount, scene.CircuitColumnCount),
                    amplitudes,
                    scene.CircuitWireCount);
            }
            else if (mark.Chances is { } chances)
            {
                DrawChanceBoxes(slot, chances);
            }
            else if (mark.Sphere)
            {
                DrawQubitSlot(mark.View, slot, mark.Column * 10 + mark.Wire, scene, QubitLayout.SphereRadius);
            }
            else
            {
                Vector3 center = slot + new Vector3(0f, 0.55f, 0f);
                Raylib.DrawCubeV(center, new Vector3(1.15f, 1.1f, 1.15f), new Color(36, 44, 62, 240));
                Raylib.DrawCubeWiresV(center, new Vector3(1.15f, 1.1f, 1.15f), Palette.Accent);
                _badgeLabels.Add((center + new Vector3(0f, 0.85f, 0f), mark.Label));
            }
        }
    }

    private void DrawQubitSlot(QubitView view, Vector3 origin, int index, SceneState scene, float radius)
    {
        Vector3 center = origin + new Vector3(0f, radius + 0.35f, 0f);

        DrawBlochSphere(center, radius);
        DrawBlochAxes(center, radius);
        BlochVector bloch = view.Bloch;
        if (!view.Mixed && scene.MotionActive && scene.MotionIndex == index)
        {
            bloch = BlochVector.Slerp(scene.MotionFrom, scene.MotionTo, scene.MotionT);
        }

        if (view.Mixed)
        {
            // Drawn in screen space after the glass sphere, which would hide a 3D dot.
            float screenRadius = radius < 0.8f ? 6f : 11f;
            _centerDots.Add((center, screenRadius));
        }
        else if (bloch.Length > 0.05f)
        {
            DrawStateVector(center, bloch, radius);
        }

        DrawAmplitudeColumns(origin + QubitLayout.ColumnOffset * (radius / QubitLayout.SphereRadius), view, index);

        if (!string.IsNullOrEmpty(view.GateBadge))
        {
            Vector3 chip = center + new Vector3(0f, radius + 0.42f, 0f);
            DrawGateChip(chip, radius / QubitLayout.SphereRadius);
            _badgeLabels.Add((chip, view.GateBadge));
        }
    }

    private void DrawBadgeLetters(SceneState scene)
    {
        int sw = Math.Max(1, Raylib.GetScreenWidth());
        int sh = Math.Max(1, Raylib.GetScreenHeight());
        Rectangle[] bands = [];
        if (scene.ShowHud)
        {
            UiFrame.Metrics frame = UiFrame.Measure(Math.Max(1, scene.Qubits.Count));
            float sx = sw / (float)frame.Width;
            float sy = sh / (float)frame.Height;
            Rectangle ScreenOf(Rectangle r) => new(r.X * sx, r.Y * sy, r.Width * sx, r.Height * sy);
            bands =
            [
                new Rectangle(0, 0, sw, frame.Top * sy),
                new Rectangle(0, sh - frame.Bottom * sy, sw, frame.Bottom * sy),
                ScreenOf(frame.Tweak),
                ScreenOf(frame.Live),
            ];
        }

        foreach ((Vector3 world, string badge) in _badgeLabels)
        {
            Vector2 screen = Raylib.GetWorldToScreen(world, _camera);
            int size = 28;
            int tw = UiType.Width(badge, size);
            var box = new Rectangle(screen.X - tw / 2f - 6f, screen.Y - size / 2f - 2f, tw + 12, size + 4);
            if (scene.ShowHud && !PlaceOutside(ref box, bands, sw, sh))
            {
                continue;
            }

            int x = (int)box.X + 6;
            int y = (int)box.Y + 2;
            Raylib.DrawRectangle((int)box.X, (int)box.Y, (int)box.Width, (int)box.Height, new Color(16, 20, 30, 220));
            UiType.Draw(badge, x, y, size, Palette.Title);
        }
    }

    /// <summary>
    /// Slide a screen-space label until it misses the HUD bands. Returns false when no clear spot remains.
    /// </summary>
    private static bool PlaceOutside(ref Rectangle box, Rectangle[] bands, int screenW, int screenH)
    {
        for (int pass = 0; pass < 6; pass++)
        {
            bool hit = false;
            foreach (Rectangle band in bands)
            {
                if (!Overlaps(box, band))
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
                    box.Y = cy < bcy ? band.Y - box.Height - 8f : band.Y + band.Height + 8f;
                }
                else
                {
                    box.X = cx < bcx ? band.X - box.Width - 8f : band.X + band.Width + 8f;
                }
            }

            if (!hit)
            {
                return box.X >= 0 && box.Y >= 0 && box.X + box.Width <= screenW && box.Y + box.Height <= screenH;
            }
        }

        foreach (Rectangle band in bands)
        {
            if (Overlaps(box, band))
            {
                return false;
            }
        }

        return box.X >= 0 && box.Y >= 0 && box.X + box.Width <= screenW && box.Y + box.Height <= screenH;
    }

    private static bool Overlaps(Rectangle a, Rectangle b) =>
        a.X < b.X + b.Width && a.X + a.Width > b.X && a.Y < b.Y + b.Height && a.Y + a.Height > b.Y;

    private void DrawBlochSphere(Vector3 center, float radius)
    {
        bool hover = IsHover(HoverKind.BlochSphere) || IsHover(HoverKind.QubitSlot);
        Color fill = hover ? new Color(90, 120, 170, 80) : Palette.Sphere;
        Color wire = hover ? Palette.Accent : Palette.SphereWire;

        Raylib.DrawSphereEx(center, radius, 24, 24, fill);
        Raylib.DrawSphereWires(center, radius, 16, 16, wire);

        DrawLatitude(center, 0f, Palette.Grid, radius);
        DrawLongitude(center, 0f, Palette.Grid, radius);
        DrawLongitude(center, 90f, Raylib.Fade(Palette.Grid, 0.55f), radius);
    }

    private void DrawBlochAxes(Vector3 center, float radius)
    {
        float axis = radius + 0.12f;
        Color x = IsHover(HoverKind.AxisX) ? Palette.StateGlow : Palette.AxisX;
        Color y = IsHover(HoverKind.AxisY) ? Palette.StateGlow : Palette.AxisY;
        Color z = IsHover(HoverKind.AxisZ) ? Palette.StateGlow : Palette.AxisZ;

        Raylib.DrawLine3D(center - new Vector3(axis, 0, 0), center + new Vector3(axis, 0, 0), x);
        Raylib.DrawLine3D(center - new Vector3(0, 0, axis), center + new Vector3(0, 0, axis), y);
        Raylib.DrawLine3D(center - new Vector3(0, axis, 0), center + new Vector3(0, axis, 0), z);

        float pole0R = IsHover(HoverKind.Pole0) ? 0.09f : 0.06f;
        float pole1R = IsHover(HoverKind.Pole1) ? 0.09f : 0.06f;
        float xR = IsHover(HoverKind.AxisX) ? 0.08f : 0.05f;

        Raylib.DrawSphere(center + new Vector3(0, axis, 0), pole0R, Palette.AxisZ);
        Raylib.DrawSphere(center - new Vector3(0, axis, 0), pole1R, Palette.Amp1);
        Raylib.DrawSphere(center + new Vector3(axis, 0, 0), xR, Palette.AxisX);
    }

    private void DrawStateVector(Vector3 center, BlochVector bloch, float radius)
    {
        Vector3 tip = center + bloch.AsVector3 * radius;
        bool hover = IsHover(HoverKind.StateVector);
        Color shaft = hover ? Palette.StateGlow : Palette.State;
        float tipRadius = hover ? 0.15f : 0.11f;

        Raylib.DrawLine3D(center, tip, shaft);
        Raylib.DrawCylinderEx(center, tip, hover ? 0.05f : 0.035f, 0.01f, 10, shaft);
        Raylib.DrawSphere(tip, tipRadius, Palette.StateGlow);
        Raylib.DrawSphereWires(tip, tipRadius + 0.03f, 8, 8, Palette.State);
    }

    private void DrawAmplitudeColumns(Vector3 origin, QubitView view, int wire)
    {
        if (view.HideColumns)
        {
            return;
        }

        const float maxHeight = 2.1f;
        const float width = 0.28f;
        const float depth = 0.28f;

        float h0 = (float)view.Probability0 * maxHeight;
        float h1 = (float)view.Probability1 * maxHeight;

        Vector3 c0 = origin + new Vector3(-0.22f, h0 * 0.5f, 0f);
        Vector3 c1 = origin + new Vector3(0.22f, h1 * 0.5f, 0f);

        if (h0 > 0.02f)
        {
            Color fill = IsHover(HoverKind.BornColumn0) ? Palette.StateGlow : Palette.Amp0;
            Raylib.DrawCubeV(c0, new Vector3(width, h0, depth), fill);
            Raylib.DrawCubeWiresV(c0, new Vector3(width, h0, depth), Raylib.Fade(Color.White, 0.35f));
        }

        if (h1 > 0.02f)
        {
            Color fill = IsHover(HoverKind.BornColumn1) ? Palette.StateGlow : Palette.Amp1;
            Raylib.DrawCubeV(c1, new Vector3(width, h1, depth), fill);
            Raylib.DrawCubeWiresV(c1, new Vector3(width, h1, depth), Raylib.Fade(Color.White, 0.35f));
        }

        if (view.Preceding is not null)
        {
            DrawFadedColumn(origin + new Vector3(-0.95f, 0f, -0.35f), view.Preceding.Probability0, Palette.Amp0);
            DrawFadedColumn(origin + new Vector3(-0.55f, 0f, -0.35f), view.Preceding.Probability1, Palette.Amp1);
        }

        // A zero amplitude has no argument. A mixed wire has no single phase.
        if (!view.Mixed && view.Probability0 > 1e-4)
        {
            DrawPhaseRing(
                origin + new Vector3(-0.22f, Math.Max(h0, 0.08f) + 0.18f, 0f),
                (float)view.Phase0,
                IsHover(HoverKind.PhaseRing0) ? Palette.StateGlow : Palette.Amp0);
        }

        if (!view.Mixed && view.Probability1 > 1e-4)
        {
            DrawPhaseRing(
                origin + new Vector3(0.22f, Math.Max(h1, 0.08f) + 0.18f, 0f),
                (float)view.Phase1,
                IsHover(HoverKind.PhaseRing1) ? Palette.StateGlow : Palette.Amp1);
        }

        // Standalone kets beside the columns, drawn later in Source Code Pro at body size.
        _ketWorld.Add((origin + new Vector3(-1.25f, 1.85f, 0f), "|0>", wire, 0));
        _ketWorld.Add((origin + new Vector3(1.25f, 1.85f, 0f), "|1>", wire, 1));
    }

    private static void DrawFadedColumn(Vector3 origin, double probability, Color color)
    {
        float h = (float)probability * 1.35f;
        if (h <= 0.02f)
        {
            return;
        }

        Vector3 c = origin + new Vector3(0f, h * 0.5f, 0f);
        Raylib.DrawCubeV(c, new Vector3(0.22f, h, 0.22f), Raylib.Fade(color, 0.45f));
    }

    private void DrawOnOffBlock(Vector3 slot, double chance)
    {
        const float width = 1.15f;
        const float depth = 1.15f;
        const float height = 1.4f;
        var paper = new Color(236, 240, 232, 255);
        var ink = new Color(70, 210, 80, 255);
        var edge = new Color(36, 64, 48, 255);
        float fill = (float)Math.Clamp(chance, 0, 1) * height;
        float rest = height - fill;
        if (fill > 0.02f)
        {
            Raylib.DrawCubeV(slot + new Vector3(0f, fill * 0.5f, 0f), new Vector3(width, fill, depth), ink);
        }

        if (rest > 0.02f)
        {
            Raylib.DrawCubeV(slot + new Vector3(0f, fill + rest * 0.5f, 0f), new Vector3(width, rest, depth), paper);
        }

        Raylib.DrawCubeWiresV(slot + new Vector3(0f, height * 0.5f, 0f), new Vector3(width, height, depth), edge);
        _badgeLabels.Add((slot + new Vector3(0f, height + 0.28f, 0f), CircuitGrid.OnOffWord(chance)));
    }

    private void DrawAmplitudeBoard(Vector3 anchor, Complex[] amplitudes, int wires)
    {
        (int columns, int rows) = CircuitGrid.MatrixShape(amplitudes.Length);
        int colBits = columns <= 1 ? 0 : (int)Math.Log2(columns);
        int rowBits = rows <= 1 ? 0 : (int)Math.Log2(rows);
        float spacing = QubitLayout.SlotSpacing;
        float span = Math.Max(0, wires - 1) * spacing;
        float pitchZ = rows <= 1 ? 0f : wires <= 1 ? 1.4f : Math.Max(1.35f, span / (rows - 1));
        float pitchX = columns <= 1 ? 0f : 1.4f;
        const float foot = 1.05f;
        float z0 = wires <= 1 ? anchor.Z : (0 - (wires - 1) * 0.5f) * spacing;
        var tile = new Color(214, 230, 242, 255);
        var wash = new Color(36, 110, 200, 255);
        var edge = new Color(28, 48, 72, 255);
        for (int row = 0; row < rows; row++)
        {
            for (int column = 0; column < columns; column++)
            {
                int index = CircuitGrid.MatrixIndex(row, column, columns, colBits + rowBits);
                Complex value = index < amplitudes.Length ? amplitudes[index] : Complex.Zero;
                float x = anchor.X + (column - (columns - 1) * 0.5f) * pitchX;
                float z = z0 + row * pitchZ;
                var footCenter = new Vector3(x, 0.16f, z);
                Raylib.DrawCubeV(footCenter, new Vector3(foot, 0.32f, foot), tile);
                Raylib.DrawCubeWiresV(footCenter, new Vector3(foot, 0.32f, foot), edge);

                double p = value.MagnitudeSquared;
                float columnH = (float)p * 1.35f;
                if (columnH > 0.04f)
                {
                    Raylib.DrawCubeV(
                        new Vector3(x, 0.32f + columnH * 0.5f, z),
                        new Vector3(0.72f, columnH, 0.72f),
                        wash);
                    Raylib.DrawCubeWiresV(
                        new Vector3(x, 0.32f + columnH * 0.5f, z),
                        new Vector3(0.72f, columnH, 0.72f),
                        Raylib.Fade(Color.White, 0.35f));
                }
            }
        }

        if (columns > 1)
        {
            for (int column = 0; column < columns; column++)
            {
                float x = anchor.X + (column - (columns - 1) * 0.5f) * pitchX;
                _jointLabels.Add((new Vector3(x, 0.05f, z0 - 0.85f), CircuitGrid.AxisLabel(column, colBits)));
            }
        }

        if (rows > 1)
        {
            for (int row = 0; row < rows; row++)
            {
                float z = z0 + row * pitchZ;
                float x = anchor.X + (columns - 1) * 0.5f * pitchX + 0.85f;
                _jointLabels.Add((new Vector3(x, 0.7f, z), CircuitGrid.AxisLabel(row, rowBits)));
            }
        }
    }

    private void DrawChanceBoxes(Vector3 slot, double[] chances)
    {
        int n = chances.Length;
        float gap = Math.Min(0.48f, 2.2f / Math.Max(1, n));
        float width = gap * 0.72f;
        const float maxH = 1.7f;
        bool hot = _hover is { Kind: HoverKind.LiveState } hover &&
            Vector3.Distance(hover.Center, slot + new Vector3(0f, 0.9f, 0f)) < 0.2f;
        for (int i = 0; i < n; i++)
        {
            float x = (i - (n - 1) * 0.5f) * gap;
            Vector3 foot = slot + new Vector3(x, 0f, 0f);
            var full = new Vector3(width, maxH, width);
            Raylib.DrawCubeWiresV(foot + new Vector3(0f, maxH * 0.5f, 0f), full, hot ? Palette.Accent : Palette.Grid);
            float h = (float)chances[i] * maxH;
            if (h > 0.02f)
            {
                Color fill = (i & 1) == 0 ? Palette.Amp0 : Palette.Amp1;
                if (hot)
                {
                    fill = Palette.StateGlow;
                }

                Raylib.DrawCubeV(foot + new Vector3(0f, h * 0.5f, 0f), new Vector3(width * 0.92f, h, width * 0.92f), fill);
            }
        }
    }

    private void DrawJointBars(double[] joint, float anchorX, int[]? counts)
    {
        // Bases sit on the floor grid. Height grows up from y = 0 and does not follow the camera.
        Vector3 origin = new(anchorX, 0f, 1.05f);
        string[] names = ["00", "01", "10", "11"];
        for (int i = 0; i < 4; i++)
        {
            float h = (float)joint[i] * 1.7f;
            float x = (i - 1.5f) * 0.55f;
            if (h > 0.02f)
            {
                Vector3 c = origin + new Vector3(x, h * 0.5f, 0f);
                Color fill = i is 0 or 3 ? Palette.Amp0 : Palette.Amp1;
                Raylib.DrawCubeV(c, new Vector3(0.32f, h, 0.32f), fill);
                Raylib.DrawCubeWiresV(c, new Vector3(0.32f, h, 0.32f), Raylib.Fade(Color.White, 0.35f));
            }

            string caption = counts is { Length: 4 }
                ? $"{names[i]} {counts[i]}"
                : names[i];
            _jointLabels.Add((origin + new Vector3(x, Math.Max(h, 0.08f) + 0.28f, 0f), caption));
        }
    }

    private void DrawJointCaptions()
    {
        foreach ((Vector3 world, string text) in _jointLabels)
        {
            Vector2 screen = Raylib.GetWorldToScreen(world, _camera);
            int size = 22;
            int tw = UiType.Width(text, size, UiFace.Regular);
            UiType.Draw(text, (int)screen.X - tw / 2, (int)screen.Y, size, Palette.Title, UiFace.Regular);
        }
    }

    private void DrawGateChip(Vector3 center, float scale)
    {
        bool hover = IsHover(HoverKind.GateChip);
        Color fill = hover ? Palette.State : new Color(36, 44, 62, 240);
        Color edge = hover ? Palette.StateGlow : Palette.Accent;
        var size = new Vector3(0.55f, 0.32f, 0.18f) * Math.Max(scale, 0.55f);

        Raylib.DrawCubeV(center, size, fill);
        Raylib.DrawCubeWiresV(center, size, edge);

        // Face label via a tiny sphere stack so we stay in 3D without font atlases in Mode3D.
        Raylib.DrawSphere(center + new Vector3(0f, 0f, size.Z * 0.55f), 0.06f, edge);
    }

    private static void DrawPhaseRing(Vector3 center, float phase, Color color)
    {
        float c = MathF.Cos(phase);
        float s = MathF.Sin(phase);
        Vector3 a = center + new Vector3(0.16f * c, 0f, 0.16f * s);
        Vector3 b = center - new Vector3(0.16f * c, 0f, 0.16f * s);
        Raylib.DrawCircle3D(center, 0.16f, Vector3.UnitY, 0f, Raylib.Fade(color, 0.7f));
        Raylib.DrawSphere(a, 0.045f, color);
        Raylib.DrawLine3D(b, a, color);
    }

    private static void DrawLatitude(Vector3 center, float degrees, Color color, float radius)
    {
        const int segments = 48;
        float y = center.Y + radius * MathF.Sin(degrees * MathF.PI / 180f);
        float r = radius * MathF.Cos(degrees * MathF.PI / 180f);
        Vector3 prev = center + new Vector3(r, y - center.Y, 0f);
        for (int i = 1; i <= segments; i++)
        {
            float ang = i * MathF.Tau / segments;
            Vector3 next = new(center.X + r * MathF.Cos(ang), y, center.Z + r * MathF.Sin(ang));
            Raylib.DrawLine3D(prev, next, color);
            prev = next;
        }
    }

    private static void DrawLongitude(Vector3 center, float degrees, Color color, float radius)
    {
        const int segments = 32;
        float lon = degrees * MathF.PI / 180f;
        Vector3 prev = center + new Vector3(0f, radius, 0f);
        for (int i = 1; i <= segments; i++)
        {
            float lat = MathF.PI * 0.5f - i * MathF.PI / segments;
            Vector3 next = center + new Vector3(
                radius * MathF.Cos(lat) * MathF.Cos(lon),
                radius * MathF.Sin(lat),
                radius * MathF.Cos(lat) * MathF.Sin(lon));
            Raylib.DrawLine3D(prev, next, color);
            prev = next;
        }
    }

    private bool IsHover(HoverKind kind) => _hover is { } h && h.Kind == kind;

    private static Vector3 OrbitPosition(Vector3 target, float distance, float yawDeg, float pitchDeg)
    {
        float yaw = yawDeg * MathF.PI / 180f;
        float pitch = pitchDeg * MathF.PI / 180f;
        float cosPitch = MathF.Cos(pitch);
        return target + new Vector3(
            distance * cosPitch * MathF.Sin(yaw),
            distance * MathF.Sin(pitch),
            distance * cosPitch * MathF.Cos(yaw));
    }

    private static float Lerp(float a, float b, float t) => a + (b - a) * t;
}
