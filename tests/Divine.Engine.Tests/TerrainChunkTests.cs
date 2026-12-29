using Divine.Engine.Terrain;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Divine.Engine.Tests;

[TestClass]
public sealed class TerrainChunkTests
{
    private static TerrainChunkGrid MakeGrid() => new(new TerrainNoise(42, 0.125, 5), 7, 0.1);

    [TestMethod]
    public void SamplesAreRowMajorAndUseGlobalWorldCoordinates()
    {
        var grid = MakeGrid();
        var chunk = grid.Generate(new(-3, 5));
        Assert.AreSame(grid, chunk.Grid);
        Assert.AreEqual(new ChunkCoordinate(-3, 5), chunk.Coordinate);
        Assert.AreEqual(8, chunk.SamplesPerSide);
        Assert.AreEqual(64, chunk.Heights.Length);
        Assert.AreEqual(-2.1, chunk.OriginX);
        Assert.AreEqual(3.5, chunk.OriginZ);
        for (int z = 0; z <= 7; z++)
        for (int x = 0; x <= 7; x++)
        {
            double expected = grid.Noise.Sample2D((-21 + x) * 0.1, (35 + z) * 0.1);
            Assert.AreEqual(expected, chunk[x, z]);
            Assert.AreEqual(expected, chunk.Heights[8 * z + x]);
        }
    }

    [TestMethod]
    [DataRow(-1, -1)]
    [DataRow(-19, 27)]
    [DataRow(1000000000, -1500000000)]
    public void IndependentlyGeneratedNeighborsShareExactEdgesAndCorners(int x, int z)
    {
        var grid = MakeGrid();
        int n = grid.CellsPerSide;
        var diagonal = grid.Generate(new(x + 1, z + 1));
        var right = grid.Generate(new(x + 1, z));
        var bottom = grid.Generate(new(x, z + 1));
        var chunk = grid.Generate(new(x, z));
        for (int i = 0; i <= n; i++)
        {
            Assert.AreEqual(chunk[n, i], right[0, i]);
            Assert.AreEqual(chunk[i, n], bottom[i, 0]);
            Assert.AreEqual(bottom[n, i], diagonal[0, i]);
            Assert.AreEqual(right[i, n], diagonal[i, 0]);
        }
        Assert.AreEqual(chunk[n, n], diagonal[0, 0]);
    }

    [TestMethod]
    public void BoundariesBelongToTheirStartingChunkEvenWhenDivisionRounds()
    {
        var grid = MakeGrid();
        foreach (int i in new[] { -1000000000, -13, -1, 0, 1, 7, 23, 1000000000 })
        {
            var c = grid.Generate(new(i, i));
            var before = Math.BitDecrement(c.OriginX);
            var after = Math.BitIncrement(c.OriginZ);
            Assert.AreEqual(new ChunkCoordinate(i - 1, i), grid.GetCoordinate(before, after));
            Assert.AreEqual(c.Coordinate, grid.GetCoordinate(c.OriginX, c.OriginZ));
        }
        var wide = new TerrainChunkGrid(new TerrainNoise(1));
        Assert.AreEqual(new ChunkCoordinate(-1, 0), wide.GetCoordinate(-double.Epsilon, 0));
    }

    [TestMethod]
    public void RectangularWindowReusesOverlapAndDropsTheOutgoingStrip()
    {
        var window = new TerrainChunkWindow(MakeGrid(), 3, 1);
        Assert.IsNull(window.Center);
        Assert.IsEmpty(window.Chunks);
        var initial = window.MoveTo(new(0, 0));
        Assert.HasCount(21, initial.Added);
        Assert.IsEmpty(initial.Removed);
        var old = window.Chunks;
        var moved = window.MoveTo(new(-1, 0));
        Assert.AreEqual(18, moved.ReusedCount);
        Assert.HasCount(3, moved.Added);
        Assert.HasCount(3, moved.Removed);
        for (int z = -1; z <= 1; z++)
        {
            Assert.Contains(new ChunkCoordinate(-4, z), moved.Added);
            Assert.Contains(new ChunkCoordinate(3, z), moved.Removed);
            Assert.IsFalse(window.Chunks.ContainsKey(new(3, z)));
            for (int x = -3; x <= 2; x++)
                Assert.AreSame(old[new(x, z)], window.Chunks[new(x, z)]);
        }
        Assert.HasCount(21, old);
        Assert.HasCount(21, window.Chunks);
        var saved = window.Chunks;
        var stationary = window.MoveTo(new(-1, 0));
        Assert.AreSame(saved, window.Chunks);
        Assert.AreEqual(21, stationary.ReusedCount);
        Assert.IsEmpty(stationary.Added);
        Assert.IsEmpty(stationary.Removed);
    }

    [TestMethod]
    public void DiagonalMovementTeleportAndReturnRegenerateTheSameHeights()
    {
        var window = new TerrainChunkWindow(MakeGrid(), 1, 1);
        window.MoveTo(default);
        var first = window.Chunks[default];
        var diagonal = window.MoveTo(new(1, -1));
        Assert.AreEqual(4, diagonal.ReusedCount);
        Assert.HasCount(5, diagonal.Added);
        Assert.HasCount(5, diagonal.Removed);
        var far = window.MoveTo(new(100, 100));
        Assert.AreEqual(0, far.ReusedCount);
        Assert.HasCount(9, far.Added);
        Assert.HasCount(9, far.Removed);
        window.MoveTo(default);
        var replacement = window.Chunks[default];
        Assert.AreNotSame(first, replacement);
        window.Clear();
        Assert.IsNull(window.Center);
        Assert.IsEmpty(window.Chunks);
        Assert.IsTrue(first.Heights.SequenceEqual(replacement.Heights));
        Assert.HasCount(9, window.MoveTo(default).Added);
    }

    [TestMethod]
    public void GenerationFailureCannotPublishAPartialWindow()
    {
        var grid = new TerrainChunkGrid(new TerrainNoise(1, 1L << 50), 1);
        var window = new TerrainChunkWindow(grid, 1, 0);
        window.MoveTo(default);
        var before = window.Chunks;
        // X = 2 succeeds, but the far edge of chunk 3 reaches the noise limit.
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => window.MoveTo(new(2, 0)));
        Assert.AreSame(before, window.Chunks);
        Assert.AreEqual(default(ChunkCoordinate), window.Center!.Value);
        Assert.AreEqual(2, window.MoveTo(new(1, 0)).ReusedCount);
    }

    [TestMethod]
    public void ExtremeIndicesDoNotWrap()
    {
        var grid = new TerrainChunkGrid(new TerrainNoise(1), 2);
        var window = new TerrainChunkWindow(grid, 0, 0);
        var key = new ChunkCoordinate(int.MinValue, int.MaxValue);
        window.MoveTo(key);
        var chunk = window.Chunks[key];
        Assert.AreEqual(key, grid.GetCoordinate(chunk.OriginX, chunk.OriginZ));
        Assert.AreEqual(grid.Noise.Sample2D(-4294967294, 4294967296), chunk[2, 2]);
        var wider = new TerrainChunkWindow(grid, 1, 1);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => wider.MoveTo(key));
        Assert.IsEmpty(wider.Chunks);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => grid.GetCoordinate(0, 4294967296));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => grid.GetCoordinate(-4294967297, 0));
    }

    [TestMethod]
    public void InvalidDimensionsPositionsAndSampleIndicesAreRejected()
    {
        var grid = MakeGrid();
        var noise = grid.Noise;
        Assert.ThrowsExactly<ArgumentNullException>(() => new TerrainChunkGrid(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => new TerrainChunkWindow(null!, 1, 1));
        foreach (int n in new[] { -1, 0, 1025 })
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new TerrainChunkGrid(noise, n));
        foreach (double size in new[] { -1, 0, double.NaN, double.PositiveInfinity, double.MaxValue })
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new TerrainChunkGrid(noise, 8, size));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => grid.GetCoordinate(double.NaN, 0));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => grid.GetCoordinate(0, double.NegativeInfinity));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new TerrainChunkWindow(grid, -1, 0));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new TerrainChunkWindow(grid, 0, -1));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new TerrainChunkWindow(grid, int.MaxValue, 0));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new TerrainChunkWindow(grid, 1, int.MaxValue));
        var chunk = grid.Generate(default);
        foreach (int i in new[] { -1, 8 })
        {
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => _ = chunk[i, 1]);
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => _ = chunk[1, i]);
        }
    }
}
