using System.Numerics;

namespace Divine.Engine.Terrain;

/// <summary>Outward axes of a cube projected onto a sphere.</summary>
public enum CubeFace { PositiveX, NegativeX, PositiveY, NegativeY, PositiveZ, NegativeZ }

/// <summary>Immutable planet-local terrain. Each square face is tiled into independently generated patches.</summary>
public sealed class SphericalTerrain
{
    public TerrainNoise Noise { get; }
    public float Radius { get; }
    public float HeightScale { get; }
    public int CellsPerPatch { get; }
    public int PatchesPerSide { get; }
    public int CellsPerFace => CellsPerPatch * PatchesPerSide;

    public SphericalTerrain(TerrainNoise noise, float radius, float heightScale = 0,
        int cellsPerPatch = 64, int patchesPerSide = 1)
    {
        ArgumentNullException.ThrowIfNull(noise);
        if (!float.IsNormal(radius) || radius <= 0)
            throw new ArgumentOutOfRangeException(nameof(radius));
        if (!(heightScale >= 0 && heightScale < radius) ||
            !float.IsNormal(radius - heightScale) || !float.IsFinite(radius + heightScale))
            throw new ArgumentOutOfRangeException(nameof(heightScale));
        if (cellsPerPatch is < 1 or > 1024)
            throw new ArgumentOutOfRangeException(nameof(cellsPerPatch));
        if (patchesPerSide < 1 || patchesPerSide > 65536 / cellsPerPatch)
            throw new ArgumentOutOfRangeException(nameof(patchesPerSide));

        Noise = noise;
        Radius = radius;
        HeightScale = heightScale;
        CellsPerPatch = cellsPerPatch;
        PatchesPerSide = patchesPerSide;
    }

    /// <summary>Generate one planet-centered mesh. Patch coordinates start at zero on each face.</summary>
    public TerrainMesh Generate(CubeFace face, int patchX = 0, int patchY = 0)
    {
        if (!Enum.IsDefined(face))
            throw new ArgumentOutOfRangeException(nameof(face));
        if ((uint)patchX >= PatchesPerSide)
            throw new ArgumentOutOfRangeException(nameof(patchX));
        if ((uint)patchY >= PatchesPerSide)
            throw new ArgumentOutOfRangeException(nameof(patchY));
        return new TerrainMesh(this, face, new ChunkCoordinate(patchX, patchY));
    }

    /// <summary>Map face sample indices, including the far edge at CellsPerFace, to a unit direction.</summary>
    public Vector3 GetDirection(CubeFace face, int x, int y)
    {
        int n = CellsPerFace;
        if ((uint)x > n)
            throw new ArgumentOutOfRangeException(nameof(x));
        if ((uint)y > n)
            throw new ArgumentOutOfRangeException(nameof(y));

        // Rotate integer coordinates before normalizing. Even reversed edges use exactly the same triple.
        int u = 2 * x - n, v = 2 * y - n;
        Vector3 cube = face switch
        {
            CubeFace.PositiveX => new(n, -v, -u),
            CubeFace.NegativeX => new(-n, -v, u),
            CubeFace.PositiveY => new(u, n, v),
            CubeFace.NegativeY => new(u, -n, -v),
            CubeFace.PositiveZ => new(u, -v, n),
            CubeFace.NegativeZ => new(-u, -v, -n),
            _ => throw new ArgumentOutOfRangeException(nameof(face))
        };
        return Vector3.Normalize(cube);
    }

    /// <summary>Sample the continuous surface in a nonzero direction, independent of triangulation.</summary>
    public Vector3 GetPosition(Vector3 direction)
    {
        var radial = Unit(direction);
        return radial * SurfaceRadius(radial);
    }

    private static Vector3 Unit(Vector3 direction)
    {
        float scale = Math.Max(Math.Abs(direction.X), Math.Max(Math.Abs(direction.Y), Math.Abs(direction.Z)));
        if (!(scale > 0) || !float.IsFinite(scale))
            throw new ArgumentOutOfRangeException(nameof(direction));
        return Vector3.Normalize(direction / scale);
    }

    private float SurfaceRadius(Vector3 d)
    {
        if (HeightScale == 0)
            return Radius;
        double r = Radius;
        return (float)(r + HeightScale * Noise.Sample3D(d.X * r, d.Y * r, d.Z * r));
    }

    internal TerrainVertex Vertex(CubeFace face, int x, int y, Vector2 uv)
    {
        var d = Unit(GetDirection(face, x, y));
        if (HeightScale == 0)
            return new TerrainVertex(d * Radius, d, uv);

        float radius = SurfaceRadius(d);
        double r = Radius, step = r / CellsPerFace;
        double px = d.X * r, py = d.Y * r, pz = d.Z * r;
        double Delta(double dx, double dy, double dz) =>
            Noise.Sample3D(px + dx, py + dy, pz + dz) - Noise.Sample3D(px - dx, py - dy, pz - dz);

        // Project the 3D height gradient onto the tangent plane. No face-local axis enters the normal.
        var gradient = new Vector3((float)Delta(step, 0, 0), (float)Delta(0, step, 0), (float)Delta(0, 0, step));
        var tangent = gradient - d * Vector3.Dot(d, gradient);
        float slope = (float)(HeightScale * (double)CellsPerFace / (2.0 * radius));
        var normal = Vector3.Normalize(d - tangent * slope);
        return new TerrainVertex(d * radius, normal, uv);
    }
}
