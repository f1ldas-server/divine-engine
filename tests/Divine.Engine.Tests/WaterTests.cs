using System.Numerics;
using Divine.Engine.Physics;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Divine.Engine.Tests;

[TestClass]
public sealed class WaterTests
{
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(5);

    [TestMethod]
    public void RejectsInvalidVolumeAndUnstableTimeStep()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new SphFluid(1, 2, 4, 0.22f, Interval));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new SphFluid(4, 0, 4, 0.22f, Interval));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new SphFluid(4, 2, 129, 0.22f, Interval));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new SphFluid(4, 2, 4, float.NaN, Interval));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new SphFluid(4, 2, 4, 0.22f, TimeSpan.Zero));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new SphFluid(4, 2, 4, 0.1f, Interval));
    }

    [TestMethod]
    public void BoxIsRepeatableAndRemainsBoundedUnderGravity()
    {
        var a = new SphFluid(7, 3, 5, 0.25f, Interval);
        var b = new SphFluid(7, 3, 5, 0.25f, Interval);
        Assert.AreEqual(105, a.Positions.Length);
        Assert.AreEqual(15.625f, a.ParticleMass);
        Assert.AreEqual(new Vector3(-0.75f, -0.625f, -0.5f), a.Positions[0]);
        for (int i = 0; i < 400; i++)
        {
            a.Step();
            b.Step();
        }
        Assert.AreEqual(400L, a.StepCount);
        for (int i = 0; i < a.Positions.Length; i++)
        {
            Assert.AreEqual(a.Positions[i], b.Positions[i]);
            Assert.AreEqual(a.Velocities[i], b.Velocities[i]);
            Assert.AreEqual(a.Positions[i], Vector3.Clamp(a.Positions[i], a.Min, a.Max));
            Assert.IsTrue(float.IsFinite(a.Velocities[i].Length()));
        }
    }

    [TestMethod]
    public void DynamicSphereReceivesTheOppositeOfTheFluidImpulse()
    {
        using var world = new PhysicsWorld(Interval);
        var ball = world.CreateDynamicBody(100, new SphereShape(0.35f), new Vector3(0, 0.2f, 0));
        ball.LinearVelocity = new(0, -2, 0);
        var fluid = new SphFluid(6, 3, 6, 0.25f, Interval);
        var control = new SphFluid(6, 3, 6, 0.25f, Interval);
        var before = ball.LinearVelocity;
        fluid.Step(ball);
        control.Step();
        Assert.IsGreaterThan(before.Y, ball.LinearVelocity.Y);
        var total = 100 * (ball.LinearVelocity - before);
        for (int i = 0; i < fluid.Positions.Length; i++)
            total += fluid.ParticleMass * (fluid.Velocities[i] - control.Velocities[i]);
        Assert.IsLessThan(0.001f, total.Length());
        Assert.AreEqual(0L, world.StepCount);
    }

    [TestMethod]
    public void KinematicSphereDisplacesWaterWithoutChangingItsVelocity()
    {
        using var world = new PhysicsWorld(Interval);
        var sphere = world.CreateKinematicBody(Vector3.Zero, new SphereShape(0.3f));
        sphere.LinearVelocity = -Vector3.UnitY;
        var fluid = new SphFluid(5, 3, 5, 0.25f, Interval);
        fluid.Step(sphere);
        Assert.AreEqual(-Vector3.UnitY, sphere.LinearVelocity);
        foreach (var p in fluid.Positions)
            Assert.IsGreaterThan(0.3f, p.Length());
    }

    [TestMethod]
    public void InvalidCollidersLeaveTheFluidUntouched()
    {
        using var world = new PhysicsWorld(Interval);
        var box = world.CreateKinematicBody(Vector3.Zero, new BoxShape(1, 1, 1));
        var sphere = world.CreateKinematicBody(Vector3.Zero, new SphereShape(1));
        var fluid = new SphFluid(3, 2, 3, 0.25f, Interval);
        Assert.ThrowsExactly<ArgumentException>(() => fluid.Step(box));
        world.Dispose();
        Assert.ThrowsExactly<ObjectDisposedException>(() => fluid.Step(sphere));
        Assert.AreEqual(0L, fluid.StepCount);
    }

    [TestMethod]
    public void DropProducesSplashAndRebound()
    {
        using var world = new PhysicsWorld(Interval) { Gravity = -9.81f * Vector3.UnitY };
        var fluid = new SphFluid(14, 5, 14, 0.22f, Interval);
        world.CreateKinematicBody(new Vector3(0, -1.3f, 0), new BoxShape(5, 0.4f, 5));
        var ball = world.CreateDynamicBody(620, new SphereShape(0.65f), new Vector3(0, 2, 0));
        ball.LinearVelocity = new(0, -9, 0);
        for (int i = 0; i < 100; i++)
            fluid.Step();
        float peak = 0, bottom = 0;
        for (int i = 0; i < 300; i++)
        {
            world.Step();
            fluid.Step(ball);
            foreach (var p in fluid.Positions)
                peak = Math.Max(peak, p.Y);
            bottom = Math.Min(bottom, ball.Position.Y);
        }

        Assert.IsGreaterThan(0.10f, peak);
        Assert.IsLessThan(-0.20f, bottom);
        Assert.IsGreaterThan(bottom + 0.12f, ball.Position.Y);
    }
}
