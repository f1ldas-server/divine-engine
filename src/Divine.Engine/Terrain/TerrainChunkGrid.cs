namespace Divine.Engine.Terrain;

/// <summary>Signed chunk indices on the horizontal X/Z plane.</summary>
public readonly record struct ChunkCoordinate(int X, int Z);

/// <summary>Immutable terrain samples, including the shared row and column at the far edges.</summary>
public sealed class TerrainChunk
{
    private readonly double[] _heights;

    public ChunkCoordinate Coordinate { get; }
    public TerrainChunkGrid Grid { get; }
    public int SamplesPerSide => Grid.CellsPerSide + 1;
    public double OriginX => Grid.Boundary(Coordinate.X);
    public double OriginZ => Grid.Boundary(Coordinate.Z);

    /// <summary>Normalized heights in row-major order, with X varying fastest.</summary>
    public ReadOnlySpan<double> Heights => _heights;

    internal TerrainChunk(TerrainChunkGrid grid, ChunkCoordinate coordinate)
    {
        Grid = grid;
        Coordinate = coordinate;
        int side = SamplesPerSide;
        _heights = new double[side * side];
        long firstX = (long)coordinate.X * grid.CellsPerSide;
        long firstZ = (long)coordinate.Z * grid.CellsPerSide;
        for (int z = 0; z < side; z++)
        {
            double worldZ = (firstZ + z) * grid.CellSize;
            for (int x = 0; x < side; x++)
            {
                // Add in integer sample space first, so neighbors reach identical doubles at a seam.
                double worldX = (firstX + x) * grid.CellSize;
                _heights[z * side + x] = grid.Noise.Sample2D(worldX, worldZ);
            }
        }
    }

    /// <summary>Read a local sample. Both indices range from zero through CellsPerSide inclusive.</summary>
    public double this[int x, int z]
    {
        get
        {
            if ((uint)x >= SamplesPerSide)
                throw new ArgumentOutOfRangeException(nameof(x));
            if ((uint)z >= SamplesPerSide)
                throw new ArgumentOutOfRangeException(nameof(z));
            return _heights[z * SamplesPerSide + x];
        }
    }
}

/// <summary>Grid settings and independent chunk generation. Safe to share across workers.</summary>
public sealed class TerrainChunkGrid
{
    public TerrainNoise Noise { get; }
    public int CellsPerSide { get; }
    public double CellSize { get; }
    public double ChunkSize => CellsPerSide * CellSize;

    public TerrainChunkGrid(TerrainNoise noise, int cellsPerSide = 64, double cellSize = 1)
    {
        ArgumentNullException.ThrowIfNull(noise);
        if (cellsPerSide is < 1 or > 1024)
            throw new ArgumentOutOfRangeException(nameof(cellsPerSide));
        if (!(cellSize > 0) || !double.IsFinite(cellSize * cellsPerSide))
            throw new ArgumentOutOfRangeException(nameof(cellSize));

        Noise = noise;
        CellsPerSide = cellsPerSide;
        CellSize = cellSize;
    }

    public TerrainChunk Generate(ChunkCoordinate coordinate) => new(this, coordinate);

    /// <summary>Find the owning chunk. An exact boundary belongs to the chunk starting there.</summary>
    public ChunkCoordinate GetCoordinate(double worldX, double worldZ) =>
        new(Index(worldX, nameof(worldX)), Index(worldZ, nameof(worldZ)));

    internal double Boundary(long index) => (index * CellsPerSide) * CellSize;

    private int Index(double position, string name)
    {
        if (!double.IsFinite(position) || position < Boundary(int.MinValue) || position >= Boundary(1L + int.MaxValue))
            throw new ArgumentOutOfRangeException(name);

        // A rounded quotient can fall on the wrong side of an edge. Compare with the same
        // global sample positions used by generation, including for negative coordinates.
        long index = (long)Math.Floor(position / ChunkSize);
        if (position < Boundary(index))
            index--;
        else if (position >= Boundary(index + 1))
            index++;
        return checked((int)index);
    }
}
