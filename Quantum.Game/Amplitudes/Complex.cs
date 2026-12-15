namespace Quantum.Amplitudes;

/// <summary>
/// Complex amplitude a + bi used throughout the simulator.
/// Small educational type (see also <see cref="System.Numerics.Complex"/>).
/// </summary>
public readonly record struct Complex(double Real, double Imaginary = 0.0)
{
    public static Complex Zero => new(0.0);
    public static Complex One => new(1.0);

    /// <summary>|z| = sqrt(a² + b²)</summary>
    public double Magnitude => Math.Sqrt(MagnitudeSquared);

    /// <summary>|z|² = a² + b² (Born-rule contribution)</summary>
    public double MagnitudeSquared => Real * Real + Imaginary * Imaginary;

    public Complex Conjugate => this with { Imaginary = -Imaginary };

    public static Complex operator +(Complex left, Complex right) =>
        new(left.Real + right.Real, left.Imaginary + right.Imaginary);

    public static Complex operator -(Complex left, Complex right) =>
        new(left.Real - right.Real, left.Imaginary - right.Imaginary);

    public static Complex operator -(Complex value) =>
        new(-value.Real, -value.Imaginary);

    public static Complex operator *(Complex left, Complex right) =>
        new(
            left.Real * right.Real - left.Imaginary * right.Imaginary,
            left.Real * right.Imaginary + left.Imaginary * right.Real);

    public static Complex operator *(Complex value, double scalar) =>
        new(value.Real * scalar, value.Imaginary * scalar);

    public static Complex operator *(double scalar, Complex value) => value * scalar;

    public static Complex operator /(Complex value, double scalar) =>
        scalar switch
        {
            0.0 => throw new DivideByZeroException("Cannot divide a complex number by zero."),
            _ => new Complex(value.Real / scalar, value.Imaginary / scalar)
        };

    public override string ToString() => (Real, Imaginary) switch
    {
        (_, 0.0) => FormatComponent(Real),
        (0.0, _) => FormatComponent(Imaginary) + "i",
        (_, < 0) => $"{FormatComponent(Real)} - {FormatComponent(Math.Abs(Imaginary))}i",
        _ => $"{FormatComponent(Real)} + {FormatComponent(Imaginary)}i"
    };

    /// <summary>
    /// Print exact teaching values (0, 1, 1/sqrt(2)) instead of a 3-digit round
    /// that does not square back to the printed Born weight.
    /// </summary>
    private static string FormatComponent(double value)
    {
        if (Math.Abs(value) < 1e-12)
        {
            return "0";
        }

        if (Math.Abs(value - 1.0) < 1e-9)
        {
            return "1";
        }

        if (Math.Abs(value + 1.0) < 1e-9)
        {
            return "-1";
        }

        double invSqrt2 = Math.Sqrt(0.5);
        if (Math.Abs(value - invSqrt2) < 1e-9)
        {
            return "1/sqrt(2)";
        }

        if (Math.Abs(value + invSqrt2) < 1e-9)
        {
            return "-1/sqrt(2)";
        }

        return $"{value:0.######}";
    }
}
