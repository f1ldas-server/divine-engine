using System.Numerics;
using Divine.Engine.Rendering;

namespace Divine.Engine.Terrain;

/// <summary>Local position, outward unit normal and texture coordinates spanning one patch.</summary>
public readonly record struct TerrainVertex(Vector3 Position, Vector3 Normal, Vector2 TexCoord);

/// <summary>Immutable indexed triangles for a single height field. Construction requires no graphics context.</summary>
public sealed class TerrainMesh
{
    private readonly TerrainVertex[] _vertices;
    private readonly uint[] _indices;

    /// <summary>Planar chunk coordinate or the horizontal and vertical patch indices on Face.</summary>
    public ChunkCoordinate Coordinate { get; }
    /// <summary>Null for a planar chunk. Spherical vertices are relative to the planet center.</summary>
    public CubeFace? Face { get; }
    public float Radius { get; }
    public double OriginX { get; }
    public double OriginZ { get; }
    public float HeightScale { get; }
    public int CellsPerSide { get; }
    public int SampleStride { get; }
    public BoundingBox Bounds { get; }
    public ReadOnlySpan<TerrainVertex> Vertices => _vertices;
    public ReadOnlySpan<uint> Indices => _indices;
    public int TriangleCount => _indices.Length / 3;

    /// <summary>
    /// Build two upward-facing triangles per cell. Height is the signed noise value times heightScale.
    /// Smooth normals require one extra sample beyond each edge in the noise domain.
    /// </summary>
    public TerrainMesh(TerrainChunk chunk, float heightScale = 1)
    {
        ArgumentNullException.ThrowIfNull(chunk);
        if (!float.IsFinite(heightScale) || heightScale < 0)
            throw new ArgumentOutOfRangeException(nameof(heightScale));
        var grid = chunk.Grid;
        if (!float.IsNormal((float)grid.CellSize) || !float.IsFinite((float)grid.ChunkSize))
            throw new ArgumentOutOfRangeException(nameof(chunk), "Mesh spacing and extent must fit single precision.");

        Coordinate = chunk.Coordinate;
        OriginX = chunk.OriginX;
        OriginZ = chunk.OriginZ;
        HeightScale = heightScale;
        int n = grid.CellsPerSide, side = chunk.SamplesPerSide;
        CellsPerSide = n;
        SampleStride = 1;
        _vertices = new TerrainVertex[side * side];
        _indices = GridIndices(n);

        double Height(int x, int z)
        {
            if ((uint)x < side && (uint)z < side)
                return chunk[x, z];
            // Use the same global integer indices as the neighboring chunk, even when it isn't loaded.
            double worldX = ((long)Coordinate.X * n + x) * grid.CellSize;
            double worldZ = ((long)Coordinate.Z * n + z) * grid.CellSize;
            return grid.Noise.Sample2D(worldX, worldZ);
        }

        float min = float.PositiveInfinity, max = float.NegativeInfinity;
        for (int z = 0; z <= n; z++)
        {
            for (int x = 0; x <= n; x++)
            {
                float y = (float)(chunk[x, z] * heightScale);
                min = Math.Min(min, y);
                max = Math.Max(max, y);
                var position = new Vector3((float)(x * grid.CellSize), y, (float)(z * grid.CellSize));
                var uv = new Vector2((float)x / n, (float)z / n);
                // Central differences give both sides of a seam the same slope.
                double nx = (Height(x - 1, z) - Height(x + 1, z)) * heightScale;
                double ny = 2 * grid.CellSize;
                double nz = (Height(x, z - 1) - Height(x, z + 1)) * heightScale;
                double length = Math.Sqrt(nx * nx + ny * ny + nz * nz);
                var normal = new Vector3((float)(nx / length), (float)(ny / length), (float)(nz / length));
                int vertex = z * side + x;
                _vertices[vertex] = new(position, normal, uv);
            }
        }

        float width = (float)grid.ChunkSize;
        Bounds = new BoundingBox(new Vector3(0, min, 0), new Vector3(width, max, width));
    }

    internal TerrainMesh(SphericalTerrain terrain, CubeFace face, ChunkCoordinate coordinate)
    {
        Face = face;
        Coordinate = coordinate;
        Radius = terrain.Radius;
        HeightScale = terrain.HeightScale;
        CellsPerSide = terrain.CellsPerPatch;
        SampleStride = 1;
        int n = CellsPerSide, side = n + 1;
        _vertices = new TerrainVertex[side * side];
        _indices = GridIndices(n);
        for (int y = 0; y <= n; y++)
        for (int x = 0; x <= n; x++)
        {
            var uv = new Vector2((float)x / n, (float)y / n);
            _vertices[y * side + x] = terrain.Vertex(face, coordinate.X * n + x, coordinate.Z * n + y, uv);
        }
        Bounds = VertexBounds();
    }

    private static uint[] GridIndices(int n)
    {
        var indices = new uint[6 * n * n];
        int index = 0;
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            uint a = (uint)(y * (n + 1) + x), b = a + (uint)n + 1;
            indices[index++] = a;
            indices[index++] = b;
            indices[index++] = a + 1;
            indices[index++] = a + 1;
            indices[index++] = b;
            indices[index++] = b + 1;
        }
        return indices;
    }

    /// <summary>
    /// Reduce the interior of a full-resolution mesh while keeping every perimeter sample.
    /// The stride must divide CellsPerSide and leave at least two cells across. One returns this mesh.
    /// </summary>
    public TerrainMesh CreateLod(int sampleStride)
    {
        if (SampleStride != 1)
            throw new InvalidOperationException("Create each level from the full-resolution mesh.");
        if (sampleStride == 1)
            return this;
        if (sampleStride < 2 || sampleStride > CellsPerSide / 2 || CellsPerSide % sampleStride != 0)
            throw new ArgumentOutOfRangeException(nameof(sampleStride));
        return new TerrainMesh(this, sampleStride);
    }

    private TerrainMesh(TerrainMesh source, int stride)
    {
        Coordinate = source.Coordinate;
        Face = source.Face;
        Radius = source.Radius;
        OriginX = source.OriginX;
        OriginZ = source.OriginZ;
        HeightScale = source.HeightScale;
        CellsPerSide = source.CellsPerSide;
        SampleStride = stride;

        int n = CellsPerSide, side = n + 1;
        int inner = n / stride - 1; // Interior vertices per row, excluding both boundaries.
        int perimeter = inner * inner;
        _vertices = new TerrainVertex[perimeter + 4 * n];
        _indices = new uint[6 * (inner - 1) * (inner - 1) + 12 * (n + inner - 1)];
        int vertex = 0, index = 0;
        void Triangle(int a, int b, int c)
        {
            _indices[index++] = (uint)a;
            _indices[index++] = (uint)b;
            _indices[index++] = (uint)c;
        }

        for (int z = 0; z < inner; z++)
        for (int x = 0; x < inner; x++)
        {
            int a = vertex;
            _vertices[vertex++] = source._vertices[((z + 1) * side + x + 1) * stride];
            if (x + 1 < inner && z + 1 < inner)
            {
                Triangle(a, a + inner, a + 1);
                Triangle(a + 1, a + inner, a + inner + 1);
            }
        }

        // Walk the four sides in order. Connect each unit edge to the nearest interior
        // sample, filling the gap with a triangle whenever the inner index advances.
        void Stitch(int start, int step, int innerStart, int innerStep)
        {
            int anchor = innerStart;
            for (int i = 0; i < n; i++)
            {
                int outer = vertex;
                _vertices[vertex++] = source._vertices[start + i * step];
                int next = vertex == _vertices.Length ? perimeter : vertex;
                int nearest = Math.Clamp((i + stride / 2) / stride - 1, 0, inner - 1);
                int target = innerStart + nearest * innerStep;
                if (target != anchor)
                {
                    Triangle(outer, anchor, target);
                    anchor = target;
                }
                Triangle(outer, anchor, next);
            }
        }

        Stitch(0, 1, 0, 1);
        Stitch(n, side, inner - 1, inner);
        Stitch(n * side + n, -1, perimeter - 1, -1);
        Stitch(n * side, -side, perimeter - inner, -inner);
        Bounds = VertexBounds();
    }

    private BoundingBox VertexBounds()
    {
        Vector3 min = _vertices[0].Position, max = min;
        foreach (ref readonly var v in _vertices.AsSpan())
        {
            min = Vector3.Min(min, v.Position);
            max = Vector3.Max(max, v.Position);
        }
        return new BoundingBox(min, max);
    }
}
