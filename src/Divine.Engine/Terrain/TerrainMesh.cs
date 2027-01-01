using System.Numerics;
using Divine.Engine.Rendering;

namespace Divine.Engine.Terrain;

/// <summary>Chunk-local position, upward unit normal and texture coordinates spanning one chunk.</summary>
public readonly record struct TerrainVertex(Vector3 Position, Vector3 Normal, Vector2 TexCoord);

/// <summary>Immutable indexed triangles for a single height field. Construction requires no graphics context.</summary>
public sealed class TerrainMesh
{
    private readonly TerrainVertex[] _vertices;
    private readonly uint[] _indices;

    public ChunkCoordinate Coordinate { get; }
    public double OriginX { get; }
    public double OriginZ { get; }
    public float HeightScale { get; }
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
        _vertices = new TerrainVertex[side * side];
        _indices = new uint[6 * n * n];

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
        int index = 0;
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

                if (x == n || z == n)
                    continue;
                uint a = (uint)vertex, b = a + (uint)side;
                _indices[index++] = a;
                _indices[index++] = b;
                _indices[index++] = a + 1;
                _indices[index++] = a + 1;
                _indices[index++] = b;
                _indices[index++] = b + 1;
            }
        }

        float width = (float)grid.ChunkSize;
        Bounds = new BoundingBox(new Vector3(0, min, 0), new Vector3(width, max, width));
    }
}
