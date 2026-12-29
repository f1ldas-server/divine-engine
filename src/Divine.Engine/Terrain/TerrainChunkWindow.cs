using System.Collections.ObjectModel;

namespace Divine.Engine.Terrain;

/// <summary>Changes from one successful move.</summary>
public sealed record TerrainChunkChanges(
    IReadOnlyList<ChunkCoordinate> Added, IReadOnlyList<ChunkCoordinate> Removed, int ReusedCount);

/// <summary>Maintains a rectangle of terrain around a center. Move or clear it on one owning thread.</summary>
public sealed class TerrainChunkWindow
{
    private readonly TerrainChunkChanges _unchanged;
    private readonly int _count;

    public TerrainChunkGrid Grid { get; }
    public int RadiusX { get; }
    public int RadiusZ { get; }
    public ChunkCoordinate? Center { get; private set; }

    /// <summary>A read-only snapshot. A move replaces the snapshot and reuses overlapping chunks.</summary>
    public IReadOnlyDictionary<ChunkCoordinate, TerrainChunk> Chunks { get; private set; } =
        ReadOnlyDictionary<ChunkCoordinate, TerrainChunk>.Empty;

    public TerrainChunkWindow(TerrainChunkGrid grid, int radiusX, int radiusZ)
    {
        ArgumentNullException.ThrowIfNull(grid);
        ArgumentOutOfRangeException.ThrowIfNegative(radiusX);
        ArgumentOutOfRangeException.ThrowIfNegative(radiusZ);

        // Bound one full window to 128 MiB of height samples, including duplicated edges.
        long side = grid.CellsPerSide + 1;
        long capacity = (128L * 1024 * 1024) / sizeof(double) / (side * side);
        long width = 2L * radiusX + 1;
        long height = 2L * radiusZ + 1;
        if (width > capacity)
            throw new ArgumentOutOfRangeException(nameof(radiusX));
        if (height > capacity / width)
            throw new ArgumentOutOfRangeException(nameof(radiusZ));

        _count = (int)(width * height);
        _unchanged = new([], [], _count);
        Grid = grid;
        RadiusX = radiusX;
        RadiusZ = radiusZ;
    }

    /// <summary>Generate only missing chunks. Failed moves preserve the last successful window.</summary>
    public TerrainChunkChanges MoveTo(ChunkCoordinate center)
    {
        if (Center == center)
            return _unchanged;
        if (center.X < int.MinValue + RadiusX || center.X > int.MaxValue - RadiusX ||
            center.Z < int.MinValue + RadiusZ || center.Z > int.MaxValue - RadiusZ)
            throw new ArgumentOutOfRangeException(nameof(center));

        var next = new Dictionary<ChunkCoordinate, TerrainChunk>(_count);
        var added = new List<ChunkCoordinate>();
        var removed = new List<ChunkCoordinate>();
        for (int dz = -RadiusZ; dz <= RadiusZ; dz++)
        {
            for (int dx = -RadiusX; dx <= RadiusX; dx++)
            {
                var key = new ChunkCoordinate(center.X + dx, center.Z + dz);
                if (!Chunks.TryGetValue(key, out var chunk))
                {
                    chunk = Grid.Generate(key);
                    added.Add(key);
                }
                next.Add(key, chunk);
            }
        }
        foreach (var key in Chunks.Keys)
            if (!next.ContainsKey(key))
                removed.Add(key);

        Chunks = new ReadOnlyDictionary<ChunkCoordinate, TerrainChunk>(next);
        Center = center;
        return new(added.AsReadOnly(), removed.AsReadOnly(), _count - added.Count);
    }

    public void Clear()
    {
        Chunks = ReadOnlyDictionary<ChunkCoordinate, TerrainChunk>.Empty;
        Center = null;
    }
}
