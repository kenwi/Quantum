using System.Numerics;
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
    private bool _autoOrbit = true;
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

    public void Update(float deltaTime, SceneState scene)
    {
        int qubitCount = scene.Qubits.Count;
        int circuitColumns = scene.CircuitColumns?.Count ?? 0;

        // Keep the view steady while reading a tooltip.
        if (_autoOrbit && _hover is null)
        {
            if (circuitColumns == 0)
            {
                _orbitYaw += deltaTime * 12f;
                if (_orbitYaw >= 360f)
                {
                    _orbitYaw -= 360f;
                }
            }
        }

        // Extra distance when a second sphere would otherwise crop the arrow and the column.
        // A circuit row needs still more room so every column stays in frame.
        if (circuitColumns == 0)
        {
            float targetDistance = 10.2f + Math.Max(0, qubitCount - 1) * 3.4f;
            _orbitDistance = Lerp(_orbitDistance, targetDistance, 1f - MathF.Exp(-3f * deltaTime));
        }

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

        bool pitching = Raylib.IsKeyDown(KeyboardKey.Up) || Raylib.IsKeyDown(KeyboardKey.Down);
        if (Raylib.IsKeyDown(KeyboardKey.Up))
        {
            _autoOrbit = false;
            _orbitPitch = Math.Clamp(_orbitPitch - deltaTime * 40f, 8f, 80f);
        }

        if (Raylib.IsKeyDown(KeyboardKey.Down))
        {
            _autoOrbit = false;
            _orbitPitch = Math.Clamp(_orbitPitch + deltaTime * 40f, 8f, 80f);
        }

        if (!pitching && circuitColumns == 0)
        {
            _orbitPitch = Lerp(_orbitPitch, 28f, 1f - MathF.Exp(-3f * deltaTime));
        }

        if (Raylib.IsKeyPressed(KeyboardKey.O))
        {
            _autoOrbit = !_autoOrbit;
        }

        Vector3 focus;
        Vector3 cameraPos;
        Vector3 up;
        float fov;
        CameraProjection projection;
        if (circuitColumns > 0)
        {
            // Straight down on the flat grid. Orthographic so the columns do not recede.
            float span = Math.Max(0, circuitColumns - 1) * QubitLayout.SlotSpacing;
            focus = new Vector3(1.1f, QubitLayout.SphereRadius, 0f);
            cameraPos = focus + new Vector3(0f, 24f, 0f);
            up = -Vector3.UnitZ;
            fov = Math.Max(12f, span / 1.35f + 4f);
            projection = CameraProjection.Orthographic;
        }
        else
        {
            focus = new Vector3(0f, 1.1f, 0f);
            cameraPos = OrbitPosition(focus, _orbitDistance, _orbitYaw, _orbitPitch);
            up = Vector3.UnitY;
            fov = 42f;
            projection = CameraProjection.Perspective;
        }

        _camera = new Camera3D
        {
            Position = cameraPos,
            Target = focus,
            Up = up,
            FovY = fov,
            Projection = projection,
        };

        List<HoverTarget> targets = scene.CircuitColumns is { Count: > 0 }
            ? []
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
            _hover = Pick(targets, _camera);
        }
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
        if (scene.CircuitColumns is not { Count: > 0 })
        {
            DrawFloorRing(qubits.Count);
        }

        _badgeLabels.Clear();
        _ketWorld.Clear();
        _jointLabels.Clear();
        _centerDots.Clear();
        if (scene.CircuitColumns is { Count: > 0 } columns)
        {
            DrawCircuitColumns(columns, scene);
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

    private void DrawCircuitColumns(IReadOnlyList<IReadOnlyList<QubitView>> columns, SceneState scene)
    {
        // Flat 2 by N grid. Columns run along X, wires along Z, every sphere the same size.
        float spacing = QubitLayout.SlotSpacing;
        float radius = QubitLayout.SphereRadius;
        float originX = -0.5f * (columns.Count - 1) * spacing;
        float ring = Math.Max(3f, (columns.Count - 1) * spacing * 0.55f + spacing);
        Raylib.DrawCircle3D(new Vector3(0f, 0.01f, 0f), ring, Vector3.UnitX, 90f, Palette.Grid);

        for (int column = 0; column < columns.Count; column++)
        {
            IReadOnlyList<QubitView> pair = columns[column];
            for (int wire = 0; wire < pair.Count; wire++)
            {
                float z = (wire - (pair.Count - 1) * 0.5f) * spacing;
                Vector3 slot = new(originX + column * spacing, 0f, z);
                DrawQubitSlot(pair[wire], slot, column * 10 + wire, scene, radius);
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
