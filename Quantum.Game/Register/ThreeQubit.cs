using Quantum.Amplitudes;
using Quantum.Qubits;

namespace Quantum.Register;

/// <summary>
/// Three-qubit vector for the teleportation slide. Index is q0*4 + q1*2 + q2.
/// Wires: 0 is Alice's half of the Bell pair, 1 is Bob, 2 is the message.
/// </summary>
public sealed class ThreeQubit
{
    private readonly Complex[] _amp = new Complex[8];

    public static (int MessageBit, int AliceBit, Qubit Bob) Teleport(Qubit message, Random random)
    {
        var state = BellPlus(message);
        state.Cnot(control: 2, target: 0);
        state.ApplyH(2);
        int messageBit = state.Measure(2, random);
        int aliceBit = state.Measure(0, random);
        if (aliceBit == 1)
        {
            state.ApplyX(1);
        }

        if (messageBit == 1)
        {
            state.ApplyZ(1);
        }

        return (messageBit, aliceBit, FromReduced(state.Reduced(1)));
    }

    private static ThreeQubit BellPlus(Qubit message)
    {
        var state = new ThreeQubit();
        double share = Math.Sqrt(0.5);
        state._amp[0] = message.Amplitude0 * share;
        state._amp[1] = message.Amplitude1 * share;
        state._amp[6] = message.Amplitude0 * share;
        state._amp[7] = message.Amplitude1 * share;
        return state;
    }

    private static int Bit(int wire) => 1 << (2 - wire);

    private void Cnot(int control, int target)
    {
        int c = Bit(control);
        int t = Bit(target);
        for (int i = 0; i < 8; i++)
        {
            if ((i & c) == 0 || (i & t) != 0)
            {
                continue;
            }

            int j = i | t;
            (_amp[i], _amp[j]) = (_amp[j], _amp[i]);
        }
    }

    private void ApplyH(int wire)
    {
        int bit = Bit(wire);
        double share = Math.Sqrt(0.5);
        for (int i = 0; i < 8; i++)
        {
            if ((i & bit) != 0)
            {
                continue;
            }

            int j = i | bit;
            Complex a = _amp[i];
            Complex b = _amp[j];
            _amp[i] = (a + b) * share;
            _amp[j] = (a - b) * share;
        }
    }

    private void ApplyX(int wire)
    {
        int bit = Bit(wire);
        for (int i = 0; i < 8; i++)
        {
            if ((i & bit) != 0)
            {
                continue;
            }

            int j = i | bit;
            (_amp[i], _amp[j]) = (_amp[j], _amp[i]);
        }
    }

    private void ApplyZ(int wire)
    {
        int bit = Bit(wire);
        for (int i = 0; i < 8; i++)
        {
            if ((i & bit) != 0)
            {
                _amp[i] = -_amp[i];
            }
        }
    }

    private int Measure(int wire, Random random)
    {
        int bit = Bit(wire);
        double p0 = 0;
        for (int i = 0; i < 8; i++)
        {
            if ((i & bit) == 0)
            {
                p0 += _amp[i].MagnitudeSquared;
            }
        }

        int outcome = random.NextDouble() < p0 ? 0 : 1;
        double kept = 0;
        for (int i = 0; i < 8; i++)
        {
            bool on = (i & bit) != 0;
            if (on != (outcome == 1))
            {
                _amp[i] = Complex.Zero;
            }
            else
            {
                kept += _amp[i].MagnitudeSquared;
            }
        }

        double scale = Math.Sqrt(Math.Max(kept, 1e-18));
        for (int i = 0; i < 8; i++)
        {
            _amp[i] /= scale;
        }

        return outcome;
    }

    private (double P0, double P1, double X, double Y, double Z) Reduced(int wire)
    {
        int bit = Bit(wire);
        Complex coherence = Complex.Zero;
        double p0 = 0;
        double p1 = 0;
        for (int i = 0; i < 8; i++)
        {
            if ((i & bit) != 0)
            {
                continue;
            }

            int j = i | bit;
            p0 += _amp[i].MagnitudeSquared;
            p1 += _amp[j].MagnitudeSquared;
            coherence += _amp[i].Conjugate * _amp[j];
        }

        return (p0, p1, 2 * coherence.Real, 2 * coherence.Imaginary, p0 - p1);
    }

    private static Qubit FromReduced((double P0, double P1, double X, double Y, double Z) reduced)
    {
        double theta = Math.Acos(Math.Clamp(reduced.Z, -1, 1));
        double phi = Math.Atan2(reduced.Y, reduced.X);
        return Qubit.FromBloch(theta, phi);
    }
}
