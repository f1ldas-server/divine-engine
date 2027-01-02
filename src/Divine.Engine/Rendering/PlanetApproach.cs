using System.Numerics;
using Divine.Engine.Terrain;

namespace Divine.Engine.Rendering;

/// <summary>Planet-local eye and orthogonal viewing axes. Clearance is radial distance above terrain or water.</summary>
public readonly record struct PlanetView(Vector3 Position, Vector3 Forward, Vector3 Up, float Clearance);

/// <summary>A reversible, time-independent path from an orbit to a chosen point on spherical terrain.</summary>
public sealed class PlanetApproach
{
    public SphericalTerrain Terrain { get; }
    public float OrbitRadius { get; }
    public float MinimumClearance { get; }
    public float WaterEnvelope { get; }

    /// <param name="terrain">The same surface used to generate the visible meshes.</param>
    /// <param name="orbitRadius">Starting distance from the center, above all terrain and water.</param>
    /// <param name="minimumClearance">Final radial height above the higher surface.</param>
    /// <param name="waterEnvelope">Maximum radius of the waves, or zero for a dry surface.</param>
    public PlanetApproach(SphericalTerrain terrain, float orbitRadius, float minimumClearance, float waterEnvelope = 0)
    {
        ArgumentNullException.ThrowIfNull(terrain);
        if (!float.IsNormal(minimumClearance) || minimumClearance <= 0 ||
            terrain.Radius + minimumClearance == terrain.Radius)
            throw new ArgumentOutOfRangeException(nameof(minimumClearance));
        if (!float.IsFinite(waterEnvelope) || waterEnvelope < 0)
            throw new ArgumentOutOfRangeException(nameof(waterEnvelope));
        float peak = Math.Max(terrain.Radius + terrain.HeightScale, waterEnvelope);
        if (!float.IsFinite(orbitRadius) || orbitRadius <= peak + minimumClearance)
            throw new ArgumentOutOfRangeException(nameof(orbitRadius));
        Terrain = terrain;
        OrbitRadius = orbitRadius;
        MinimumClearance = minimumClearance;
        WaterEnvelope = waterEnvelope;
    }

    /// <summary>
    /// Sample from 0 (orbit) to 1 (surface). Heading is projected onto the tangent plane
    /// at the destination. Supplying the same inputs always retraces the same path.
    /// </summary>
    public PlanetView Sample(float progress, Vector3 destination, Vector3 heading)
    {
        if (!(progress >= 0 && progress <= 1))
            throw new ArgumentOutOfRangeException(nameof(progress));
        if (!float.IsNormal(destination.LengthSquared()))
            throw new ArgumentOutOfRangeException(nameof(destination));
        var end = Vector3.Normalize(destination);
        var side = Vector3.Cross(end, Vector3.Normalize(heading));
        if (!(side.LengthSquared() > 1e-10f))
            throw new ArgumentException("Supply a finite heading distinct from the radial axis.", nameof(heading));
        var tangent = Vector3.Normalize(Vector3.Cross(side, end));

        // Transport the local frame along a great circle. No global up axis or pole switch.
        float t = Smooth(progress);
        float arc = 0.38f * (1 - t) * MathF.Sqrt(1 - t);
        var (sinArc, cosArc) = MathF.SinCos(arc);
        var radial = cosArc * end - sinArc * tangent;
        var along = sinArc * end + cosArc * tangent;
        float surface = Math.Max(WaterEnvelope, Terrain.GetMeshRadius(radial));

        // Geometric spacing gives fine control near the surface. Both endpoints ease to rest.
        double start = OrbitRadius - (double)surface;
        float clearance = progress == 0 ? (float)start : progress == 1 ? MinimumClearance :
            (float)(start * Math.Pow(MinimumClearance / start, t));
        float tilt = 1.43f * Smooth(Math.Clamp((progress - 0.14f) / 0.65f, 0, 1));
        var (sinTilt, cosTilt) = MathF.SinCos(tilt);
        return new PlanetView(radial * (surface + clearance),
            sinTilt * along - cosTilt * radial, cosTilt * along + sinTilt * radial, clearance);
    }

    private static float Smooth(float x) => x * x * (3 - 2 * x);
}
