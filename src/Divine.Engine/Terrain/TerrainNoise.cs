using System.Runtime.CompilerServices;

namespace Divine.Engine.Terrain;

/// <summary>Seeded, continuous value noise. Instances are immutable and can be shared by sampling threads.</summary>
public sealed class TerrainNoise
{
    private readonly record struct Octave(ulong Salt, double Frequency, double Weight);

    private readonly Octave[] _layers;
    private readonly double _totalWeight;

    public int Seed { get; }
    public double Frequency { get; }
    public int Octaves => _layers.Length;
    public double Lacunarity { get; }
    public double Persistence { get; }

    /// <summary>
    /// Frequency is the number of lattice cells per world unit. Each additional octave multiplies
    /// the frequency by lacunarity and its contribution by persistence.
    /// </summary>
    public TerrainNoise(int seed, double frequency = 1, int octaves = 1,
        double lacunarity = 2, double persistence = 0.5)
    {
        if (!double.IsFinite(frequency) || frequency <= 0)
            throw new ArgumentOutOfRangeException(nameof(frequency));
        if (octaves is < 1 or > 16)
            throw new ArgumentOutOfRangeException(nameof(octaves));
        if (!double.IsFinite(lacunarity) || lacunarity < 1)
            throw new ArgumentOutOfRangeException(nameof(lacunarity));
        if (!(persistence > 0 && persistence <= 1))
            throw new ArgumentOutOfRangeException(nameof(persistence));

        Seed = seed;
        Frequency = frequency;
        Lacunarity = lacunarity;
        Persistence = persistence;
        _layers = new Octave[octaves];
        double weight = 1;
        for (int i = 0; i < octaves; i++)
        {
            if (!double.IsFinite(frequency))
                throw new ArgumentOutOfRangeException(nameof(lacunarity), "Octave frequency overflowed.");
            ulong key = ((ulong)unchecked((uint)seed) << 32) | (uint)i;
            _layers[i] = new Octave(Mix(key ^ 0x9E3779B97F4A7C15UL), frequency, weight);
            _totalWeight += weight;
            weight *= persistence;
            frequency *= lacunarity;
        }
    }

    /// <summary>Sample the Z = 0 plane in [-1, 1].</summary>
    public double Sample2D(double x, double y) => Sample3D(x, y, 0);

    /// <summary>Sample a world position in [-1, 1]. Scaled coordinates must have magnitude below 2^52.</summary>
    public double Sample3D(double x, double y, double z)
    {
        ValidateCoordinate(x, nameof(x));
        ValidateCoordinate(y, nameof(y));
        ValidateCoordinate(z, nameof(z));

        double sum = 0;
        foreach (var layer in _layers)
        {
            double fx = x * layer.Frequency, fy = y * layer.Frequency, fz = z * layer.Frequency;
            long ix = (long)Math.Floor(fx), iy = (long)Math.Floor(fy), iz = (long)Math.Floor(fz);
            double u = Fade(fx - ix), v = Fade(fy - iy);
            ulong corner = unchecked(layer.Salt + (ulong)ix * XStep + (ulong)iy * YStep + (ulong)iz * ZStep);
            double value = Plane(corner, u, v);
            if (fz != iz)
                value = Lerp(value, Plane(unchecked(corner + ZStep), u, v), Fade(fz - iz));
            sum += layer.Weight * value;
        }
        return Math.Clamp(sum / _totalWeight, -1, 1);
    }

    private void ValidateCoordinate(double value, string name)
    {
        // Beyond this range adjacent representable doubles can be a whole lattice cell apart.
        if (!(Math.Abs(value) * _layers[^1].Frequency < (1L << 52)))
            throw new ArgumentOutOfRangeException(name);
    }

    private const ulong XStep = 0xD6E8FEB86659FD93UL;
    private const ulong YStep = 0xA5A3564E27F8862BUL;
    private const ulong ZStep = 0x8CB92BA72F3D8DD7UL;

    private static double Plane(ulong corner, double u, double v)
    {
        unchecked
        {
            double lower = Lerp(Value(corner), Value(corner + XStep), u);
            double upper = Lerp(Value(corner + YStep), Value(corner + XStep + YStep), u);
            return Lerp(lower, upper, v);
        }
    }

    // Quintic interpolation makes the first two derivatives zero at cell boundaries.
    private static double Fade(double t) => t * t * t * (t * (6 * t - 15) + 10);
    private static double Lerp(double a, double b, double t) => a + (b - a) * t;

    private static double Value(ulong key) => (Mix(key) >> 11) * (1.0 / (1L << 52)) - 1;

    // SplitMix64 finalizer. Lattice values depend only on coordinates, seed and octave.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ulong Mix(ulong value)
    {
        unchecked
        {
            value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
            value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
            return value ^ (value >> 31);
        }
    }
}
