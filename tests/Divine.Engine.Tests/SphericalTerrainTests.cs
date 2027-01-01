using System.Numerics;
using Divine.Engine.Terrain;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Divine.Engine.Tests;

[TestClass]
public sealed class SphericalTerrainTests
{
    private static SphericalTerrain Planet(int seed = 42) =>
        new(new TerrainNoise(seed, 0.035, 5), 100, 14, cellsPerPatch: 8, patchesPerSide: 2);

    [TestMethod]
    public void UndisplacedSphereHasSixAxisCentersAndRadialNormals()
    {
        var sphere = new SphericalTerrain(new TerrainNoise(9), 12, cellsPerPatch: 6);
        Vector3[] axes = [Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitZ];
        foreach (var face in Enum.GetValues<CubeFace>())
        {
            var mesh = sphere.Generate(face);
            Assert.AreEqual(axes[(int)face], sphere.GetDirection(face, 3, 3));
            Assert.AreEqual(axes[(int)face] * 12, mesh.Vertices[24].Position);
            foreach (var v in mesh.Vertices)
            {
                Assert.AreEqual(12f, v.Position.Length(), 2e-6f);
                Assert.AreEqual(v.Normal * 12, v.Position);
            }
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AllFacesFormAClosedOutwardSurfaceWithSharedNormals(bool mixedLevels)
    {
        var terrain = Planet();
        var vertices = new Dictionary<Vector3, Vector3>();
        var edges = new HashSet<(Vector3, Vector3)>();
        int triangles = 0;
        foreach (var face in Enum.GetValues<CubeFace>())
        for (int y = 0; y < 2; y++)
        for (int x = 0; x < 2; x++)
        {
            int stride = mixedLevels ? 1 << (((int)face + x + 2 * y) % 3) : 1;
            var mesh = terrain.Generate(face, x, y).CreateLod(stride);
            Assert.AreEqual(face, mesh.Face);
            Assert.AreEqual(new ChunkCoordinate(x, y), mesh.Coordinate);
            Assert.AreEqual(terrain.Radius, mesh.Radius);
            Assert.AreEqual(terrain.HeightScale, mesh.HeightScale);
            Assert.AreEqual(stride, mesh.SampleStride);
            var min = new Vector3(float.MaxValue);
            var max = new Vector3(float.MinValue);
            foreach (var v in mesh.Vertices)
            {
                min = Vector3.Min(min, v.Position);
                max = Vector3.Max(max, v.Position);
                Assert.AreEqual(1f, v.Normal.Length(), 2e-6f);
                Assert.IsGreaterThan(0f, Vector3.Dot(v.Position, v.Normal));
                if (!vertices.TryAdd(v.Position, v.Normal))
                    Assert.AreEqual(vertices[v.Position], v.Normal);
            }
            Assert.AreEqual(min, mesh.Bounds.Min);
            Assert.AreEqual(max, mesh.Bounds.Max);
            for (int i = 0; i < mesh.Indices.Length; i += 3)
            {
                Vector3 a = mesh.Vertices[(int)mesh.Indices[i]].Position;
                Vector3 b = mesh.Vertices[(int)mesh.Indices[i + 1]].Position;
                Vector3 c = mesh.Vertices[(int)mesh.Indices[i + 2]].Position;
                Assert.IsGreaterThan(0f, Vector3.Dot(a, Vector3.Cross(b - a, c - a)));
                Assert.IsTrue(edges.Add((a, b)));
                Assert.IsTrue(edges.Add((b, c)));
                Assert.IsTrue(edges.Add((c, a)));
                triangles++;
            }
        }
        foreach (var (a, b) in edges)
            Assert.Contains((b, a), edges);
        Assert.AreEqual(2, vertices.Count - edges.Count / 2 + triangles);
        if (!mixedLevels)
        {
            Assert.HasCount(6 * 16 * 16 + 2, vertices);
            Assert.AreEqual(12 * 16 * 16, triangles);
        }
    }

    [TestMethod]
    public void SamplePositionsFollowSignedThreeDimensionalNoiseAndPatchUvs()
    {
        var terrain = Planet();
        var face = CubeFace.NegativeZ;
        var mesh = terrain.Generate(face, 1, 0);
        bool hasSlopes = false;
        for (int y = 0; y <= 8; y++)
        for (int x = 0; x <= 8; x++)
        {
            var v = mesh.Vertices[y * 9 + x];
            var d = terrain.GetDirection(face, 8 + x, y);
            Assert.AreEqual(new Vector2(x / 8f, y / 8f), v.TexCoord);
            Assert.AreEqual(terrain.GetPosition(d), v.Position);
            double noise = terrain.Noise.Sample3D(d.X * 100.0, d.Y * 100.0, d.Z * 100.0);
            Assert.AreEqual(100 + noise * 14, v.Position.Length(), 0.0001);
            hasSlopes |= Vector3.Dot(v.Normal, d) < 0.99f;
        }
        Assert.IsTrue(hasSlopes);
    }

    [TestMethod]
    public void DirectionsAreIndependentOfMagnitudeAndHandleExtremeFiniteInputs()
    {
        var terrain = Planet();
        var point = terrain.GetPosition(Vector3.UnitY);
        Assert.AreEqual(point, terrain.GetPosition(new(0, float.MaxValue, 0)));
        Assert.AreEqual(point, terrain.GetPosition(new(0, float.Epsilon, 0)));
        Assert.AreEqual(point, terrain.Generate(CubeFace.PositiveY).Vertices[^1].Position);
    }

    [TestMethod]
    public void IndependentGenerationDependsOnSeedAndNotPatchOrder()
    {
        var planet = Planet();
        var first = planet.Generate(CubeFace.PositiveX, 1, 1);
        var other = Planet(43).Generate(CubeFace.PositiveX, 1, 1);
        Assert.IsFalse(first.Vertices.SequenceEqual(other.Vertices));
        Parallel.For(0, 12, i =>
        {
            planet.Generate((CubeFace)(i % 6));
            var again = planet.Generate(CubeFace.PositiveX, 1, 1);
            Assert.IsTrue(first.Vertices.SequenceEqual(again.Vertices));
            Assert.IsTrue(first.Indices.SequenceEqual(again.Indices));
        });
    }

    [TestMethod]
    public void InvalidGeometryAndSampleCoordinatesAreRejected()
    {
        var planet = Planet();
        var noise = planet.Noise;
        Assert.ThrowsExactly<ArgumentNullException>(() => new SphericalTerrain(null!, 1));
        foreach (float radius in new[] { -1f, 0, float.NaN, float.PositiveInfinity, float.Epsilon })
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new SphericalTerrain(noise, radius));
        foreach (float scale in new[] { -1f, 10, 11, float.NaN, float.PositiveInfinity })
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new SphericalTerrain(noise, 10, scale));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new SphericalTerrain(noise, 1, cellsPerPatch: 0));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new SphericalTerrain(noise, 1, cellsPerPatch: 1025));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new SphericalTerrain(noise, 1, patchesPerSide: 0));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new SphericalTerrain(noise, 1, patchesPerSide: int.MaxValue));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => planet.Generate((CubeFace)6));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => planet.Generate(CubeFace.PositiveX, -1, 0));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => planet.Generate(CubeFace.PositiveX, 0, 2));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => planet.GetDirection(CubeFace.PositiveZ, 17, 0));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => planet.GetDirection(CubeFace.NegativeY, 0, -1));
        foreach (var direction in new[] { Vector3.Zero, new Vector3(float.NaN, 1, 0), new Vector3(0, 1, float.PositiveInfinity) })
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => planet.GetPosition(direction));
    }
}
