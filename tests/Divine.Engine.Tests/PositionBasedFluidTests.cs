using System.Numerics;
using Divine.Engine.Physics;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Divine.Engine.Tests;

[TestClass]
public sealed class PositionBasedFluidTests
{
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(5);

    [TestMethod]
    public void InvalidInputsFailBeforeAdvancing()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new PositionBasedFluid(1, 3, 5, 0.2f, Interval));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new PositionBasedFluid(4, 3, 5, float.NaN, Interval));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new PositionBasedFluid(4, 3, 5, 0.2f, TimeSpan.Zero));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new PositionBasedFluid(4, 3, 5, 0.2f, Interval, -1));
        var fluid = new PositionBasedFluid(4, 3, 5, 0.2f, Interval);
        using var world = new PhysicsWorld(Interval);
        var box = world.CreateKinematicBody(Vector3.Zero, new BoxShape(1, 1, 1));
        Assert.ThrowsExactly<ArgumentException>(() => fluid.Step(box));
        var sphere = world.CreateKinematicBody(Vector3.Zero, new SphereShape(0.2f));
        world.Dispose();
        Assert.ThrowsExactly<ObjectDisposedException>(() => fluid.Step(sphere));
        Assert.AreEqual(0L, fluid.StepCount);
    }

    [TestMethod]
    public void RestingFluidStaysQuietAndRepeatable()
    {
        var a = new PositionBasedFluid(9, 4, 7, 0.22f, Interval, 8);
        var b = new PositionBasedFluid(9, 4, 7, 0.22f, Interval, 8);
        var spray = new FluidSpray(a, 32);
        for (int i = 0; i < 250; i++)
        {
            a.Step();
            b.Step();
            spray.Step();
        }
        Assert.AreEqual(252, a.Positions.Length);
        Assert.AreEqual(0, spray.Drops.Length);
        Assert.IsTrue(a.Positions.SequenceEqual(b.Positions));
        Assert.IsTrue(a.Velocities.SequenceEqual(b.Velocities));
        foreach (var v in a.Velocities)
            Assert.IsLessThan(0.2f, v.Length());
        foreach (var p in a.Positions)
            Assert.IsLessThan(0f, p.Y);
    }

    [TestMethod]
    public void BuoyancyMatchesTheSubmergedCap()
    {
        using var world = new PhysicsWorld(Interval);
        const float radius = 0.25f, mass = 30;
        var body = world.CreateDynamicBody(mass, new SphereShape(radius));
        foreach (float height in new[] { radius, 0f, -radius })
        {
            var fluid = new PositionBasedFluid(8, 5, 8, 0.2f, Interval);
            body.Position = new(0, height, 0);
            body.LinearVelocity = default;
            fluid.Step(body);
            float fraction = (1 - height / radius) / 2;
            float volume = fraction * 4 * MathF.PI * radius * radius * radius / 3;
            float expected = volume * 1000 * 9.81f * 0.005f / mass;
            Assert.AreEqual(expected, body.LinearVelocity.Y, 0.00001f);
        }
        Assert.AreEqual(0L, world.StepCount);
    }

    [TestMethod]
    public void DragOpposesRelativeMotionWithoutReversingIt()
    {
        using var world = new PhysicsWorld(Interval);
        var body = world.CreateDynamicBody(0.5f, new SphereShape(0.2f), new Vector3(0, -0.3f, 0));
        body.LinearVelocity = new(3, 0, 0);
        new PositionBasedFluid(8, 5, 8, 0.2f, Interval).Step(body);
        Assert.IsGreaterThan(0f, body.LinearVelocity.X);
        Assert.IsLessThan(3f, body.LinearVelocity.X);
    }

    [TestMethod]
    public void SubdivisionIsLocalBoundedAndVolumePreserving()
    {
        using var world = new PhysicsWorld(Interval);
        var sphere = world.CreateKinematicBody(new Vector3(0, 0.45f, 0), new SphereShape(0.3f));
        sphere.LinearVelocity = -2 * Vector3.UnitY;
        var fluid = new PositionBasedFluid(10, 4, 10, 0.22f, Interval, 4);
        fluid.Step(sphere);
        Assert.AreEqual(428, fluid.Positions.Length);
        float volume = 0;
        for (int i = 0; i < fluid.Positions.Length; i++)
        {
            volume += fluid.VolumeFractions[i];
            if (fluid.VolumeFractions[i] < 1)
                Assert.IsLessThan(0.55f, fluid.Positions[i].Length());
        }
        Assert.AreEqual(400f, volume);
        fluid.Step(sphere);
        Assert.AreEqual(fluid.Capacity, fluid.Positions.Length);
        Assert.AreEqual(-2 * Vector3.UnitY, sphere.LinearVelocity);
    }

    [TestMethod]
    public void SprayRequiresOneUpdatePerStep()
    {
        var fluid = new PositionBasedFluid(6, 3, 6, 0.2f, Interval);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new FluidSpray(fluid, 0));
        var spray = new FluidSpray(fluid, 2);
        Assert.ThrowsExactly<InvalidOperationException>(spray.Step);
        fluid.Step();
        spray.Step();
        Assert.ThrowsExactly<InvalidOperationException>(spray.Step);
    }

    [TestMethod]
    public void EntryProducesSprayThenDampedReboundWithoutFloorContact()
    {
        using var world = new PhysicsWorld(Interval) { Gravity = -9.81f * Vector3.UnitY };
        var fluid = new PositionBasedFluid(14, 5, 14, 0.22f, Interval, 48);
        var spray = new FluidSpray(fluid, 64);
        var sphere = world.CreateDynamicBody(320, new SphereShape(0.65f), new Vector3(0, 2, 0));
        float bottom = 2, crest = 0, rebound = 0, foam = 0, lateSpeed = 0;
        int drops = 0;
        for (int i = 0; i < 950; i++)
        {
            world.Step();
            fluid.Step(sphere);
            spray.Step();
            bottom = Math.Min(bottom, sphere.Position.Y);
            if (i > 180) rebound = Math.Max(rebound, sphere.Position.Y);
            if (i > 800) lateSpeed = Math.Max(lateSpeed, Math.Abs(sphere.LinearVelocity.Y));
            foreach (var p in fluid.Positions)
                crest = Math.Max(crest, p.Y);
            foreach (float amount in spray.Foam)
                foam = Math.Max(foam, amount);
            drops = Math.Max(drops, spray.Drops.Length);
        }
        Assert.IsGreaterThan(fluid.Min.Y + 0.65f, bottom);
        Assert.IsLessThan(0.08f, bottom);
        Assert.IsGreaterThan(0.12f, crest);
        Assert.IsGreaterThan(0.28f, rebound);
        Assert.IsLessThan(0.18f, lateSpeed);
        Assert.IsGreaterThan(0.5f, foam);
        Assert.IsGreaterThan(0, drops);
        Assert.IsLessThanOrEqualTo(64, drops);
        Assert.AreEqual(0, spray.Drops.Length);
        foreach (var p in fluid.Positions)
            Assert.AreEqual(p, Vector3.Clamp(p, fluid.Min, fluid.Max));
    }
}
