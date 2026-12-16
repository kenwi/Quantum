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
    private readonly List<KetAnchor> _ketAnchors = [];

    public readonly record struct KetAnchor(Vector2 Screen, string Text, int Wire, int Outcome);

    public IReadOnlyList<KetAnchor> KetAnchors => _ketAnchors;

    /// <summary>When set (enum name), pick that kind for demos/screenshots without moving the mouse.</summary>
    public string? ForceHoverKind { get; set; }

    public HoverTarget? Hover => _hover;

    public void Update(float deltaTime, SceneState scene)
    {
        int qubitCount = scene.Qubits.Count;

        // Keep the view steady while reading a tooltip.
        if (_autoOrbit && _hover is null)
        {
            _orbitYaw += deltaTime * 12f;
            if (_orbitYaw >= 360f)
            {
                _orbitYaw -= 360f;
            }
        }

        // Extra distance when a second sphere would otherwise crop the arrow and the column.
        float targetDistance = 10.2f + Math.Max(0, qubitCount - 1) * 3.4f;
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

        if (Raylib.IsKeyPressed(KeyboardKey.O))
        {
            _autoOrbit = !_autoOrbit;
        }

        Vector3 focus = new(0f, 1.1f, 0f);
        Vector3 cameraPos = OrbitPosition(focus, _orbitDistance, _orbitYaw, _orbitPitch);
        _camera = new Camera3D
        {
            Position = cameraPos,
            Target = focus,
            Up = Vector3.UnitY,
            FovY = 42f,
            Projection = CameraProjection.Perspective,
        };

        List<HoverTarget> targets = HoverCatalog.Build(scene, QubitLayout.SphereRadius, QubitLayout.SlotSpacing);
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

        Raylib.DrawGrid(16, 1f);
        DrawFloorRing(qubits.Count);

        _badgeLabels.Clear();
        _ketWorld.Clear();
        _jointLabels.Clear();
        float originX = -0.5f * (qubits.Count - 1) * QubitLayout.SlotSpacing;
        for (int i = 0; i < qubits.Count; i++)
        {
            Vector3 slot = new(originX + i * QubitLayout.SlotSpacing, 0f, 0f);
            DrawQubitSlot(qubits[i], slot, i, scene);
        }

        if (scene.Joint is { Length: 4 } joint)
        {
            DrawJointBars(joint, scene.Qubits.Count);
        }

        Raylib.EndMode3D();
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

    private void DrawQubitSlot(QubitView view, Vector3 origin, int index, SceneState scene)
    {
        Vector3 center = origin + new Vector3(0f, 1.25f, 0f);

        DrawBlochSphere(center);
        DrawBlochAxes(center);
        BlochVector bloch = view.Bloch;
        if (!view.Mixed && scene.MotionActive && scene.MotionIndex == index)
        {
            bloch = BlochVector.Slerp(scene.MotionFrom, scene.MotionTo, scene.MotionT);
        }

        if (!view.Mixed && bloch.Length > 0.05f)
        {
            DrawStateVector(center, bloch);
        }

        Vector3 columns = RaiseAboveHud(origin + QubitLayout.ColumnOffset, scene.Qubits.Count);
        DrawAmplitudeColumns(columns, view, index);

        if (!string.IsNullOrEmpty(view.GateBadge))
        {
            Vector3 chip = center + new Vector3(0f, QubitLayout.SphereRadius + 0.55f, 0f);
            DrawGateChip(chip);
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

    private void DrawBlochSphere(Vector3 center)
    {
        bool hover = IsHover(HoverKind.BlochSphere) || IsHover(HoverKind.QubitSlot);
        Color fill = hover ? new Color(90, 120, 170, 80) : Palette.Sphere;
        Color wire = hover ? Palette.Accent : Palette.SphereWire;

        Raylib.DrawSphereEx(center, QubitLayout.SphereRadius, 24, 24, fill);
        Raylib.DrawSphereWires(center, QubitLayout.SphereRadius, 16, 16, wire);

        DrawLatitude(center, 0f, Palette.Grid);
        DrawLongitude(center, 0f, Palette.Grid);
        DrawLongitude(center, 90f, Raylib.Fade(Palette.Grid, 0.55f));
    }

    private void DrawBlochAxes(Vector3 center)
    {
        float axis = QubitLayout.SphereRadius + 0.18f;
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

    private void DrawStateVector(Vector3 center, BlochVector bloch)
    {
        Vector3 tip = center + bloch.AsVector3 * QubitLayout.SphereRadius;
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

    private Vector3 RaiseAboveHud(Vector3 world, int qubitCount)
    {
        if (qubitCount <= 0)
        {
            return world;
        }

        UiFrame.Metrics frame = UiFrame.Measure(qubitCount);
        int screenH = Math.Max(1, Raylib.GetScreenHeight());
        float tweakTop = frame.Tweak.Y / frame.Height * screenH;
        float footerTop = (frame.Height - frame.Bottom) / (float)frame.Height * screenH;
        float limit = MathF.Min(tweakTop, footerTop) - 16f;

        // The near bottom corner is what lands in the tweak panel.
        var front = new Vector3(0f, 0f, 0.35f);
        for (int step = 0; step < 16; step++)
        {
            Vector2 screen = Raylib.GetWorldToScreen(world + front, _camera);
            if (screen.Y <= limit)
            {
                break;
            }

            world.Y += 0.22f;
        }

        return world;
    }

    private void DrawJointBars(double[] joint, int qubitCount)
    {
        Vector3 origin = RaiseAboveHud(new Vector3(0f, 1.45f, 1.05f), qubitCount);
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

            _jointLabels.Add((origin + new Vector3(x, Math.Max(h, 0.08f) + 0.28f, 0f), names[i]));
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

    private void DrawGateChip(Vector3 center)
    {
        bool hover = IsHover(HoverKind.GateChip);
        Color fill = hover ? Palette.State : new Color(36, 44, 62, 240);
        Color edge = hover ? Palette.StateGlow : Palette.Accent;
        var size = new Vector3(0.55f, 0.32f, 0.18f);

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

    private static void DrawLatitude(Vector3 center, float degrees, Color color)
    {
        const int segments = 48;
        float y = center.Y + QubitLayout.SphereRadius * MathF.Sin(degrees * MathF.PI / 180f);
        float r = QubitLayout.SphereRadius * MathF.Cos(degrees * MathF.PI / 180f);
        Vector3 prev = center + new Vector3(r, y - center.Y, 0f);
        for (int i = 1; i <= segments; i++)
        {
            float ang = i * MathF.Tau / segments;
            Vector3 next = new(center.X + r * MathF.Cos(ang), y, center.Z + r * MathF.Sin(ang));
            Raylib.DrawLine3D(prev, next, color);
            prev = next;
        }
    }

    private static void DrawLongitude(Vector3 center, float degrees, Color color)
    {
        const int segments = 32;
        float lon = degrees * MathF.PI / 180f;
        Vector3 prev = center + new Vector3(0f, QubitLayout.SphereRadius, 0f);
        for (int i = 1; i <= segments; i++)
        {
            float lat = MathF.PI * 0.5f - i * MathF.PI / segments;
            Vector3 next = center + new Vector3(
                QubitLayout.SphereRadius * MathF.Cos(lat) * MathF.Cos(lon),
                QubitLayout.SphereRadius * MathF.Sin(lat),
                QubitLayout.SphereRadius * MathF.Cos(lat) * MathF.Sin(lon));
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
