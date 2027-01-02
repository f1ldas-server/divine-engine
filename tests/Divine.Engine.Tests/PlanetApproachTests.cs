using System.Numerics;
using Divine.Engine.Rendering;
using Divine.Engine.Terrain;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Divine.Engine.Tests;

[TestClass]
public sealed class PlanetApproachTests
{
    private static SphericalTerrain World() =>
        new(new TerrainNoise(42, frequency: 0.042, octaves: 7, persistence: 0.56), 100, 6, 48, 4);

    [TestMethod]
    public void MeshRadiusMatchesBothTrianglesOnEveryFaceAndPatch()
    {
        var terrain = new SphericalTerrain(new TerrainNoise(17), 40, 12, 4, 2);
        foreach (var face in Enum.GetValues<CubeFace>())
        for (int y = 0; y < 2; y++)
        for (int x = 0; x < 2; x++)
        {
            var mesh = terrain.Generate(face, x, y);
            for (int i = 0; i < mesh.Indices.Length; i += 3)
            {
                var a = mesh.Vertices[(int)mesh.Indices[i]].Position;
                var b = mesh.Vertices[(int)mesh.Indices[i + 1]].Position;
                var c = mesh.Vertices[(int)mesh.Indices[i + 2]].Position;
                var interior = 0.2f * a + 0.31f * b + 0.49f * c;
                Assert.AreEqual(interior.Length(), terrain.GetMeshRadius(3 * interior), 0.0001f);
                Assert.AreEqual(a.Length(), terrain.GetMeshRadius(a), 0.0001f);
                var edge = (a + b) / 2;
                Assert.AreEqual(edge.Length(), terrain.GetMeshRadius(edge), 0.0001f);
            }
        }
    }

    [TestMethod]
    public void DryLandingUsesTheRenderedTriangleInsteadOfTheIdealSphere()
    {
        var terrain = new SphericalTerrain(new TerrainNoise(1), 100, cellsPerPatch: 1);
        var path = new PlanetApproach(terrain, 300, 1);
        var view = path.Sample(1, Vector3.UnitZ, Vector3.UnitY);
        Assert.AreEqual(100 / MathF.Sqrt(3) + 1, view.Position.Z, 0.0001f);
        Assert.AreEqual(1f, view.Clearance);
        Assert.IsGreaterThan(0.98f, Vector3.Dot(view.Forward, Vector3.UnitY));
    }

    [TestMethod]
    public void TravelIsReversibleAndEasesFromOrbitToWaveClearance()
    {
        var path = new PlanetApproach(World(), 366, 0.64f, 100.7f);
        var destination = Vector3.Normalize(new Vector3(1, 1, 1));
        var heading = new Vector3(-1, 0, 1);
        PlanetView At(float t) => path.Sample(t, destination, heading);
        var orbit = At(0);
        Assert.AreEqual(366, orbit.Position.Length(), 0.0001f);
        Assert.IsLessThan(0.0001f, (Vector3.Normalize(orbit.Position) + orbit.Forward).Length());
        var down = new PlanetView[501];
        for (int i = 0; i < down.Length; i++)
            down[i] = At(i / 500f);
        for (int i = down.Length - 1; i >= 0; i--)
            Assert.AreEqual(down[i], At(i / 500f));
        Assert.IsLessThan(0.1f, Vector3.Distance(down[0].Position, down[1].Position));
        Assert.IsLessThan(0.01f, Vector3.Distance(down[^1].Position, down[^2].Position));
        Assert.AreEqual(0.64f, down[^1].Clearance);
        Assert.IsLessThan(0.00001f, Vector3.Distance(destination, Vector3.Normalize(down[^1].Position)));
    }

    [TestMethod]
    public void FlightMaintainsClearanceAndAnOrthonormalFrameAcrossPolesAndSeams()
    {
        var path = new PlanetApproach(World(), 366, 0.64f, 100.7f);
        Vector3[] sites = [Vector3.UnitY, -Vector3.UnitY, new(1, 1, -1), new(1, 0, 1), new(0, -1, 1)];
        foreach (var site in sites)
        {
            var previous = path.Sample(0, site, Vector3.UnitX);
            for (int i = 1; i <= 600; i++)
            {
                var view = path.Sample(i / 600f, site, Vector3.UnitX);
                var floor = Math.Max(path.WaterEnvelope, path.Terrain.GetMeshRadius(view.Position));
                Assert.AreEqual(view.Clearance, view.Position.Length() - floor, 0.0002f);
                Assert.IsGreaterThanOrEqualTo(path.MinimumClearance, view.Clearance);
                Assert.AreEqual(1, view.Up.Length(), 0.00001f);
                Assert.AreEqual(1, view.Forward.Length(), 0.00001f);
                Assert.AreEqual(0, Vector3.Dot(view.Up, view.Forward), 0.00001f);
                Assert.IsGreaterThan(0.999f, Vector3.Dot(previous.Up, view.Up));
                Assert.IsGreaterThan(0.999f, Vector3.Dot(previous.Forward, view.Forward));
                previous = view;
            }
        }
    }

    [TestMethod]
    public void OceanEnvelopeAndHigherLandEachSetTheFinalHeight()
    {
        var terrain = World();
        var path = new PlanetApproach(terrain, 366, 0.64f, 100.7f);
        bool sea = false, land = false;
        for (int i = 0; i < 80; i++)
        {
            var site = new Vector3(MathF.Cos(i), 0, MathF.Sin(i));
            var view = path.Sample(1, site, Vector3.UnitY);
            float ground = terrain.GetMeshRadius(site);
            if (ground > path.WaterEnvelope) land = true;
            else sea = true;
            Assert.AreEqual(Math.Max(path.WaterEnvelope, ground) + 0.64f, view.Position.Length(), 0.0001f);
        }
        Assert.IsTrue(sea && land);
    }

    [TestMethod]
    public void InvalidFlightInputsAreRejected()
    {
        var terrain = World();
        Assert.ThrowsExactly<ArgumentNullException>(() => new PlanetApproach(null!, 366, 1));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new PlanetApproach(terrain, 105, 1));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new PlanetApproach(terrain, 366, 0));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new PlanetApproach(terrain, 366, 1, float.NaN));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => terrain.GetMeshRadius(Vector3.Zero));
        var path = new PlanetApproach(terrain, 366, 1);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => path.Sample(-1, Vector3.UnitX, Vector3.UnitY));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => path.Sample(float.NaN, Vector3.UnitX, Vector3.UnitY));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => path.Sample(1, Vector3.Zero, Vector3.UnitY));
        Assert.ThrowsExactly<ArgumentException>(() => path.Sample(0, Vector3.UnitX, -Vector3.UnitX));
        Assert.ThrowsExactly<ArgumentException>(() => path.Sample(0, Vector3.UnitX, Vector3.Zero));
    }
}
