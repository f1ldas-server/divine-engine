using System.Numerics;
using Divine.Engine.Astronomy;
using Divine.Engine.Ecs;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Divine.Engine.Tests;

[TestClass]
public sealed class DoublePrecisionTests
{
    [TestMethod]
    [DataRow(6_371_000.0)]
    [DataRow(150_000_000_000.0)]
    [DataRow(-150_000_000_000.0)]
    public void CentimetresSurviveUntilTheLocalConversion(double distance)
    {
        var site = new WorldPosition(distance, -distance, distance);
        var step = site + new Vector3d(0.01, -0.01, 0.01);
        Assert.AreEqual((float)step.X, (float)site.X);
        var local = step.ToLocal(site);
        Assert.AreEqual(0.01f, local.X, 0.000016f);
        Assert.AreEqual(-0.01f, local.Y, 0.000016f);
        Assert.AreEqual(0.01f, local.Z, 0.000016f);
        Assert.AreEqual(-local, site.ToLocal(step));
        Assert.AreEqual(Vector3.Zero, site.ToLocal(site));
    }

    [TestMethod]
    public void DistantTilesShareTheSameLocalEdgeAfterMoving()
    {
        var site = new WorldPosition(150_000_000_000, 0, 0);
        var corner = site + new Vector3d(-64, 0, -64);
        var next = corner + new Vector3d(64, 0, 0);
        var reference = next + new Vector3d(32, 0, 32);
        Assert.AreEqual(new Vector3(-32, 0, -32), next.ToLocal(reference));
        Assert.AreEqual(next.ToLocal(reference), corner.ToLocal(reference) + new Vector3(64, 0, 0));
        Assert.AreEqual(64.0, next.DistanceTo(corner));
    }

    [TestMethod]
    public void PositionsAndDisplacementsHaveDistinctArithmetic()
    {
        var a = new WorldPosition(150_000_000_000, 0, -7);
        var delta = new Vector3d(0.125, -0.25, 0.5);
        var b = a + delta;
        Assert.AreEqual(delta, b - a);
        Assert.AreEqual(a, b - delta);
        Assert.AreEqual(-delta, a - b);
        Assert.AreEqual(delta + delta, 2 * delta);
        Assert.AreEqual(delta, (delta * 2) / 2);
        Assert.AreEqual(new Vector3d(Vector3.UnitZ),
            Vector3d.Cross(new Vector3d(Vector3.UnitX), new Vector3d(Vector3.UnitY)));
        Assert.AreEqual(0.0, Vector3d.Dot(delta, new Vector3d(2, 1, 0)));
    }

    [TestMethod]
    public void LengthAndNormalizationHandleExtremeScales()
    {
        Assert.AreEqual(5e200, new Vector3d(3e200, 4e200, 0).Length(), 1e186);
        Assert.AreEqual(double.Epsilon, new Vector3d(0, double.Epsilon, 0).Length());
        foreach (double value in new[] { double.Epsilon, 1.0, double.MaxValue })
        {
            var direction = new Vector3d(value, -value, 0).Normalized();
            Assert.AreEqual(1.0, direction.Length(), 1e-15);
            Assert.AreEqual(Math.Sqrt(0.5), direction.X, 1e-15);
            Assert.AreEqual(-direction.X, direction.Y);
        }
        Assert.ThrowsExactly<InvalidOperationException>(() => default(Vector3d).Normalized());
    }

    [TestMethod]
    public void RejectsNonFiniteComponentsAndOutOfRangeConversions()
    {
        foreach (double invalid in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
        {
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new WorldPosition(invalid, 0, 0));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new Vector3d(0, invalid, 0));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new Vector3d(0, 0, invalid));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => _ = default(Vector3d) / invalid);
        }
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => _ = default(Vector3d) / 0);
        var far = new WorldPosition(double.MaxValue, 0, 0);
        Assert.AreEqual(Vector3.Zero, far.ToLocal(far));
        Assert.ThrowsExactly<OverflowException>(() => far.ToLocal(default));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => _ = far + new Vector3d(double.MaxValue, 0, 0));
    }

    [TestMethod]
    public void RegistrySnapshotsPreserveExactCoordinates()
    {
        var point = new WorldPosition(150_000_000_000.01, -6_371_000.001, 0.125);
        var velocity = new Vector3d(-0.01, Math.PI, 1e-12);
        var registry = new EntityRegistry();
        var id = registry.Create();
        registry.Components<WorldPosition>().Add(id, point);
        registry.Components<Vector3d>().Add(id, velocity);
        var serializer = new EntityRegistrySerializer()
            .Register<WorldPosition>("position").Register<Vector3d>("velocity");
        using var buffer = new MemoryStream();
        serializer.Serialize(registry, buffer);
        buffer.Position = 0;
        var copy = serializer.Deserialize(buffer);
        var loaded = copy.Query<WorldPosition, Vector3d>().Single();
        Assert.AreEqual(point, copy.Components<WorldPosition>().Get(loaded));
        Assert.AreEqual(velocity, copy.Components<Vector3d>().Get(loaded));
    }
}
