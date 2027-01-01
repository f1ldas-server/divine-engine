using System.Numerics;

namespace Divine.Engine.Rendering;

/// <summary>Exponential molecular and aerosol layers around a spherical planet, in planet-local units.</summary>
public sealed class PlanetAtmosphere
{
    public float Radius { get; }
    public float Thickness { get; }
    public Vector3 Rayleigh { get; }
    public float Mie { get; }
    public float RayleighScaleHeight { get; }
    public float MieScaleHeight { get; }
    public float Anisotropy { get; }

    /// <summary>Scattering coefficients are inverse lengths. Scale heights are lengths above the base radius.</summary>
    public PlanetAtmosphere(float radius, float thickness, Vector3 rayleigh, float mie,
        float rayleighScaleHeight, float mieScaleHeight, float anisotropy = 0.76f)
    {
        if (!(radius > 0) || !float.IsNormal(radius))
            throw new ArgumentOutOfRangeException(nameof(radius));
        if (!(thickness > 0 && radius + thickness > radius) || !float.IsFinite(radius + thickness))
            throw new ArgumentOutOfRangeException(nameof(thickness));
        if (!float.IsFinite(rayleigh.X) || !float.IsFinite(rayleigh.Y) || !float.IsFinite(rayleigh.Z)
            || rayleigh.X < 0 || rayleigh.Y < 0 || rayleigh.Z < 0)
            throw new ArgumentOutOfRangeException(nameof(rayleigh));
        if (!float.IsFinite(mie) || mie < 0)
            throw new ArgumentOutOfRangeException(nameof(mie));
        if (!(rayleighScaleHeight > 0) || !float.IsNormal(rayleighScaleHeight))
            throw new ArgumentOutOfRangeException(nameof(rayleighScaleHeight));
        if (!(mieScaleHeight > 0) || !float.IsNormal(mieScaleHeight))
            throw new ArgumentOutOfRangeException(nameof(mieScaleHeight));
        if (!(anisotropy > -1 && anisotropy < 1))
            throw new ArgumentOutOfRangeException(nameof(anisotropy));

        Radius = radius;
        Thickness = thickness;
        Rayleigh = rayleigh;
        Mie = mie;
        RayleighScaleHeight = rayleighScaleHeight;
        MieScaleHeight = mieScaleHeight;
        Anisotropy = anisotropy;
    }

    /// <summary>
    /// Fraction of direct sunlight reaching a point in the shell. The cosine is measured
    /// between the outward radial direction and the direction toward the sun.
    /// </summary>
    public Vector3 SunTransmittance(float altitude, float sunCosine)
    {
        if (!(altitude >= 0 && altitude <= Thickness))
            throw new ArgumentOutOfRangeException(nameof(altitude));
        if (!(sunCosine >= -1 && sunCosine <= 1))
            throw new ArgumentOutOfRangeException(nameof(sunCosine));

        double r = (double)Radius + altitude;
        double along = r * sunCosine;
        double aboveBase = altitude * (r + Radius);
        if (along < 0 && along * along > aboveBase)
            return Vector3.Zero;

        double outer = (double)Radius + Thickness;
        double remaining = (Thickness - (double)altitude) * (outer + r);
        double root = Math.Sqrt(along * along + remaining);
        double length = along > 0 ? remaining / (root + along) : root - along;
        const int steps = 64;
        double molecular = 0, aerosol = 0;
        for (int i = 0; i < steps; i++)
        {
            // Shorter intervals near the observer resolve the dense lower layers.
            double start = length * i * i / (steps * steps);
            double end = length * (i + 1) * (i + 1) / (steps * steps);
            double t = (start + end) * 0.5;
            double h = Math.Max(0, Math.Sqrt(r * r + t * (2 * along + t)) - Radius);
            molecular += (end - start) * Math.Exp(-h / RayleighScaleHeight);
            aerosol += (end - start) * Math.Exp(-h / MieScaleHeight);
        }
        float Channel(float coefficient) => (float)Math.Exp(-molecular * coefficient - aerosol * Mie);
        return new Vector3(Channel(Rayleigh.X), Channel(Rayleigh.Y), Channel(Rayleigh.Z));
    }
}
