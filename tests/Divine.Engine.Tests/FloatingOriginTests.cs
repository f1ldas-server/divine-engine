using System.Numerics;
using Divine.Engine.Astronomy;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Divine.Engine.Tests;

[TestClass]
public sealed class FloatingOriginTests
{
    private static readonly WorldPosition Site = new(150_000_000_000, -6_371_000, -150_000_000_000);

    [TestMethod]
    public void FollowsRadialThresholdInThreeDimensionsOnce()
    {
        var origin = new FloatingOrigin(13, Site);
        var inside = Site + new Vector3d(3, -4, 11);
        Assert.IsNull(origin.Follow(inside));
        Assert.AreEqual(Site, origin.Position);
        Assert.AreEqual(0L, origin.ShiftCount);

        var focus = Site + new Vector3d(3, -4, 12);
        var shift = origin.Follow(focus)!.Value;
        Assert.AreEqual(Site, shift.Previous);
        Assert.AreEqual(focus, shift.Current);
        Assert.AreEqual(new Vector3d(3, -4, 12), shift.Displacement);
        Assert.AreEqual(Vector3.Zero, origin.ToLocal(focus));
        Assert.IsNull(origin.Follow(focus));
        Assert.IsNull(origin.Follow(inside));
        Assert.AreEqual(1L, origin.ShiftCount);
    }

    [TestMethod]
    public void RecenterPreservesLocalRelationshipsAndWorldPositions()
    {
        var origin = new FloatingOrigin(128, Site);
        var camera = origin.ToWorld(new Vector3(64, 3, 0));
        var marker = origin.ToWorld(new Vector3(64.125f, 4, -10));
        var eye = origin.ToLocal(camera);
        var point = origin.ToLocal(marker);
        Assert.IsNull(origin.Follow(camera));
        var shift = origin.Recenter(camera)!.Value;
        Assert.AreEqual(Vector3.Zero, shift.Rebase(eye));
        Assert.AreEqual(point - eye, shift.Rebase(point));
        Assert.AreEqual(origin.ToLocal(marker), shift.Rebase(point));
        Assert.AreEqual(marker, origin.ToWorld(shift.Rebase(point)));
        Assert.IsNull(origin.Recenter(camera));
        Assert.AreEqual(1L, origin.ShiftCount);
    }

    [TestMethod]
    public void LongTravelHasNoAccumulatedWorldDrift()
    {
        var origin = new FloatingOrigin(128, Site);
        var marker = Site + new Vector3d(0.01, 0, -0.01);
        var initial = origin.ToLocal(marker);
        for (int i = 1; i <= 4096; i++)
        {
            int steps = i <= 2048 ? i : 4096 - i;
            var focus = Site + new Vector3d(64 * steps, 0, 0);
            origin.Follow(focus);
            Assert.IsLessThan(128f, origin.ToLocal(focus).Length());
        }
        Assert.AreEqual(2048L, origin.ShiftCount);
        Assert.AreEqual(Site, origin.Position);
        Assert.AreEqual(initial, origin.ToLocal(marker));
    }

    [TestMethod]
    public void HugeJumpDoesNotRequireAFloatDisplacement()
    {
        var origin = new FloatingOrigin(100);
        var far = new WorldPosition(1e100, 0, -1e100);
        var shift = origin.Follow(far)!.Value;
        Assert.AreEqual(1L, origin.ShiftCount);
        Assert.AreEqual(Vector3.Zero, origin.ToLocal(far));
        Assert.ThrowsExactly<OverflowException>(() => shift.Rebase(Vector3.Zero));
    }

    [TestMethod]
    public void RebasingSubtractsBeforeNarrowingTheDisplacement()
    {
        var origin = new FloatingOrigin(1);
        var shift = origin.Follow(new WorldPosition(16_777_216.25, 0, 0))!.Value;
        Assert.AreEqual(-0.25f, shift.Rebase(new Vector3(16_777_216, 0, 0)).X);
    }

    [TestMethod]
    public void InvalidSettingsAndUnrepresentableShiftsLeaveStateIntact()
    {
        foreach (var radius in new[] { -1, 0, double.NaN, double.PositiveInfinity })
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new FloatingOrigin(radius));
        var start = new WorldPosition(double.MaxValue, 0, 0);
        var origin = new FloatingOrigin(1, start);
        var opposite = new WorldPosition(-double.MaxValue, 0, 0);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => origin.Follow(opposite));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => origin.Recenter(opposite));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => origin.ToWorld(new Vector3(float.NaN)));
        Assert.AreEqual(start, origin.Position);
        Assert.AreEqual(0L, origin.ShiftCount);
    }
}
