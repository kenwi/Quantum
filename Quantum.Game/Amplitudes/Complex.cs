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
        (_, 0.0) => $"{Real:0.###}",
        (0.0, _) => $"{Imaginary:0.###}i",
        (_, < 0) => $"{Real:0.###} - {Math.Abs(Imaginary):0.###}i",
        _ => $"{Real:0.###} + {Imaginary:0.###}i"
    };
}
