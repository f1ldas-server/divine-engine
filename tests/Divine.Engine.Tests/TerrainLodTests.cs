using System.Numerics;
using Divine.Engine.Rendering;
using Divine.Engine.Terrain;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Divine.Engine.Tests;

[TestClass]
public sealed class TerrainLodTests
{
    private static TerrainMesh Surface(int cells = 64) =>
        new(new TerrainChunkGrid(new TerrainNoise(42, 0.083, 5), cells).Generate(new(-2, 1)), 72);

    [TestMethod]
    [DataRow(4, 2)]
    [DataRow(12, 3)]
    [DataRow(64, 2)]
    [DataRow(64, 4)]
    [DataRow(64, 8)]
    [DataRow(512, 2)]
    public void ReducedTopologyCoversTheChunkWithOnlyUnitBoundaryEdgesOpen(int cells, int stride)
    {
        var full = Surface(cells);
        var mesh = full.CreateLod(stride);
        int inner = cells / stride - 1;
        Assert.AreEqual(inner * inner + 4 * cells, mesh.Vertices.Length);
        Assert.AreEqual(2 * inner * inner + 4 * cells - 2, mesh.TriangleCount);
        Assert.IsLessThan(full.TriangleCount, mesh.TriangleCount);
        Assert.AreEqual(stride, mesh.SampleStride);
        Assert.AreEqual(cells, mesh.CellsPerSide);
        Assert.AreEqual(full.Coordinate, mesh.Coordinate);
        Assert.AreEqual(full.OriginX, mesh.OriginX);
        Assert.AreEqual(full.OriginZ, mesh.OriginZ);
        Assert.AreEqual(full.HeightScale, mesh.HeightScale);

        var open = new HashSet<(int, int)>();
        void Edge(int a, int b)
        {
            if (!open.Remove((b, a)))
                Assert.IsTrue(open.Add((a, b)));
        }
        float twiceArea = 0;
        for (int i = 0; i < mesh.Indices.Length; i += 3)
        {
            int a = (int)mesh.Indices[i], b = (int)mesh.Indices[i + 1], c = (int)mesh.Indices[i + 2];
            var p = mesh.Vertices[a].Position;
            float area = Vector3.Cross(mesh.Vertices[b].Position - p, mesh.Vertices[c].Position - p).Y;
            Assert.IsGreaterThan(0f, area);
            twiceArea += area;
            Edge(a, b);
            Edge(b, c);
            Edge(c, a);
        }
        Assert.AreEqual(2f * cells * cells, twiceArea);
        Assert.HasCount(4 * cells, open);
        foreach (var (a, b) in open)
        {
            var p = mesh.Vertices[a].Position;
            var q = mesh.Vertices[b].Position;
            Assert.IsTrue((p.X == q.X && (p.X == 0 || p.X == cells) && Math.Abs(p.Z - q.Z) == 1) ||
                          (p.Z == q.Z && (p.Z == 0 || p.Z == cells) && Math.Abs(p.X - q.X) == 1));
        }

        var positions = new HashSet<Vector3>();
        var min = new Vector3(float.MaxValue);
        var max = new Vector3(float.MinValue);
        foreach (var vertex in mesh.Vertices)
        {
            var p = vertex.Position;
            Assert.IsTrue(positions.Add(p));
            Assert.AreEqual(full.Vertices[(int)p.Z * (cells + 1) + (int)p.X], vertex);
            min = Vector3.Min(min, p);
            max = Vector3.Max(max, p);
        }
        Assert.AreEqual(min, mesh.Bounds.Min);
        Assert.AreEqual(max, mesh.Bounds.Max);
    }

    [TestMethod]
    public void IndependentLevelsShareEveryBoundaryPositionAndNormal()
    {
        var grid = new TerrainChunkGrid(new TerrainNoise(7, 0.1, 4), 16, 0.3);
        var center = new TerrainMesh(grid.Generate(new(-1, -1)), 24);
        var east = new TerrainMesh(grid.Generate(new(0, -1)), 24);
        var south = new TerrainMesh(grid.Generate(new(-1, 0)), 24);
        foreach (int stride in new[] { 1, 2, 4, 8 })
        {
            var local = center.CreateLod(stride).Vertices.ToArray();
            foreach (int other in new[] { 1, 2, 4, 8 })
            {
                var right = east.CreateLod(other).Vertices.ToArray();
                var down = south.CreateLod(other).Vertices.ToArray();
                float size = (float)grid.ChunkSize;
                for (int i = 0; i <= 16; i++)
                {
                    float t = i / 16f;
                    var a = local.Single(v => v.TexCoord == new Vector2(1, t));
                    var b = right.Single(v => v.TexCoord == new Vector2(0, t));
                    Assert.AreEqual(a.Position, b.Position + Vector3.UnitX * size);
                    Assert.AreEqual(a.Normal, b.Normal);
                    a = local.Single(v => v.TexCoord == new Vector2(t, 1));
                    b = down.Single(v => v.TexCoord == new Vector2(t, 0));
                    Assert.AreEqual(a.Position, b.Position + Vector3.UnitZ * size);
                    Assert.AreEqual(a.Normal, b.Normal);
                }
            }
        }
    }

    [TestMethod]
    public void SelectionReducesTrianglesWithDistanceAndKeepsHistoryNearThresholds()
    {
        var full = Surface();
        TerrainMesh[] levels = [full, full.CreateLod(2), full.CreateLod(4)];
        var selector = new LodSelector([500, 250]);
        int Select(float span, int previous = -1)
        {
            var transform = Matrix4x4.CreateTranslation(-32, 0, -32)
                * Matrix4x4.CreateScale(span / 32000, 0.001f, 0.001f);
            return selector.Select(full.Bounds, transform, 1000, 1000, previous);
        }
        Assert.AreEqual(8192, levels[Select(550)].TriangleCount);
        Assert.AreEqual(2176, levels[Select(300)].TriangleCount);
        Assert.AreEqual(704, levels[Select(200)].TriangleCount);
        Assert.AreEqual(0, Select(480, 0));
        Assert.AreEqual(1, Select(520, 1));
        Assert.AreEqual(2, Select(100, 0));
    }

    [TestMethod]
    public void InvalidStridesAndRepeatedReductionAreRejected()
    {
        var mesh = Surface();
        Assert.AreSame(mesh, mesh.CreateLod(1));
        foreach (int stride in new[] { int.MinValue, 0, 3, 64, int.MaxValue })
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => mesh.CreateLod(stride));
        Assert.ThrowsExactly<InvalidOperationException>(() => mesh.CreateLod(2).CreateLod(4));
    }
}
