using System.Numerics;
using Quantum.Qubits;
using Amp = Quantum.Amplitudes.Complex;

namespace Quantum.State;

/// <summary>
/// Bloch-sphere coordinates derived from a qubit's amplitudes.
/// Geometry is generated from live state - no hand-authored scene graph per example.
/// </summary>
public readonly record struct BlochVector(float X, float Y, float Z)
{
    /// <summary>
    /// World mapping: Bloch X -> world X, Bloch Z -> world Y (up), Bloch Y -> world Z.
    /// So |0> / |1> sit on the vertical poles of the drawn sphere.
    /// </summary>
    public Vector3 AsVector3 => new(X, Z, Y);

    public float Length => MathF.Sqrt(X * X + Y * Y + Z * Z);

    /// <summary>
    /// Maps |psi> = alpha|0> + beta|1> to the Bloch ball:
    /// x = 2 Re(alpha* beta), y = 2 Im(alpha* beta), z = |alpha|² - |beta|².
    /// </summary>
    public static BlochVector FromQubit(IQubit qubit)
    {
        Amp a = qubit.Amplitude0;
        Amp b = qubit.Amplitude1;

        float x = (float)(2.0 * (a.Real * b.Real + a.Imaginary * b.Imaginary));
        float y = (float)(2.0 * (a.Real * b.Imaginary - a.Imaginary * b.Real));
        float z = (float)(qubit.Probability0 - qubit.Probability1);

        return new BlochVector(x, y, z);
    }

    /// <summary>
    /// Great-circle blend of two Bloch vectors. Endpoints are normalized first so the
    /// result stays on the pure-state sphere (a straight chord would pass inside the ball).
    /// </summary>
    public static BlochVector Slerp(BlochVector from, BlochVector to, float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        Vector3 a = Unit(from);
        Vector3 b = Unit(to);
        float dot = Math.Clamp(Vector3.Dot(a, b), -1f, 1f);
        float omega = MathF.Acos(dot);
        if (omega < 1e-4f)
        {
            return new BlochVector(b.X, b.Y, b.Z);
        }

        if (omega > MathF.PI - 1e-3f)
        {
            // Antipodes have no unique great circle. Rotate through +X so the arc
            // stays on the sphere and is not edge-on to the usual camera.
            Vector3 pivot = MathF.Abs(a.X) < 0.9f ? Vector3.UnitX : Vector3.UnitZ;
            Vector3 axis = Vector3.Normalize(Vector3.Cross(a, pivot));
            float angle = MathF.PI * t;
            Vector3 rotated = a * MathF.Cos(angle) + Vector3.Cross(axis, a) * MathF.Sin(angle);
            return new BlochVector(rotated.X, rotated.Y, rotated.Z);
        }

        float sinOmega = MathF.Sin(omega);
        float w0 = MathF.Sin((1f - t) * omega) / sinOmega;
        float w1 = MathF.Sin(t * omega) / sinOmega;
        Vector3 blended = a * w0 + b * w1;
        return new BlochVector(blended.X, blended.Y, blended.Z);
    }

    private static Vector3 Unit(BlochVector v)
    {
        float length = v.Length;
        if (length < 1e-8f)
        {
            return Vector3.UnitY;
        }

        return new Vector3(v.X / length, v.Y / length, v.Z / length);
    }
}
