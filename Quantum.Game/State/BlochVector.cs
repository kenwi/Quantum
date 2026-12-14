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

    public static BlochVector Lerp(BlochVector from, BlochVector to, float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return new BlochVector(
            from.X + (to.X - from.X) * t,
            from.Y + (to.Y - from.Y) * t,
            from.Z + (to.Z - from.Z) * t);
    }
}
