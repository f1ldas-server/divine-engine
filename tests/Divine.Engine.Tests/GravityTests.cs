using System.Numerics;
using Divine.Engine.Physics;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Divine.Engine.Tests;

[TestClass]
public sealed class GravityTests
{
    [TestMethod]
    public void GravityDefaultsToZeroAndBelongsToOneWorld()
    {
        var interval = TimeSpan.FromMilliseconds(125);
        using var space = new PhysicsWorld(interval);
        using var planet = new PhysicsWorld(interval) { Gravity = -8 * Vector3.UnitY };
        var drifting = space.CreateDynamicBody(1, 1);
        var falling = planet.CreateDynamicBody(1, 1);
        drifting.LinearVelocity = falling.LinearVelocity = Vector3.UnitX;

        space.Step();
        planet.Step();

        Assert.AreEqual(Vector3.Zero, space.Gravity);
        Assert.AreEqual(Vector3.UnitX, drifting.LinearVelocity);
        Assert.AreEqual(new Vector3(1, -1, 0), falling.LinearVelocity);
    }

    [TestMethod]
    public void AccelerationIgnoresMassAndShapeAndLeavesKinematicMotionAndSpinAlone()
    {
        using var world = new PhysicsWorld(TimeSpan.FromMilliseconds(125));
        var light = world.CreateDynamicBody(1, 1);
        var platform = world.CreateKinematicBody(10 * Vector3.UnitY, new BoxShape(2, 1, 2));
        var heavy = world.CreateDynamicBody(20, new SphereShape(0.5f));
        light.AngularVelocity = platform.AngularVelocity = Vector3.UnitZ;
        platform.LinearVelocity = Vector3.UnitX;
        world.Gravity = new Vector3(2, -8, 4);

        Advance(world, 8);

        // Each step moves using the new velocity. The eight displacements sum to 36 * g * dt².
        Assert.AreEqual(world.Gravity, light.LinearVelocity);
        Assert.AreEqual(world.Gravity, heavy.LinearVelocity);
        Assert.AreEqual(36f / 64f * world.Gravity, light.Position);
        Assert.AreEqual(light.Position, heavy.Position);
        Assert.AreEqual(Vector3.UnitZ, light.AngularVelocity);
        Assert.AreEqual(Vector3.Zero, heavy.AngularVelocity);
        Assert.AreEqual(Vector3.UnitZ, platform.AngularVelocity);
        Assert.AreEqual(Vector3.UnitX, platform.LinearVelocity);
        Assert.AreEqual(new Vector3(1, 10, 0), platform.Position);
    }

    [TestMethod]
    public void ChangingAndDisablingGravityPreservesMomentumUntilTheNextStep()
    {
        using var world = new PhysicsWorld(TimeSpan.FromMilliseconds(250));
        var body = world.CreateDynamicBody(2, 1);
        body.ApplyLinearImpulse(4 * Vector3.UnitY);
        world.Gravity = -12 * Vector3.UnitY;
        world.Step();
        world.Gravity = 8 * Vector3.UnitY;
        Assert.AreEqual(1L, world.StepCount);
        Assert.AreEqual(-Vector3.UnitY, body.LinearVelocity);
        Assert.AreEqual(-0.25f, body.Position.Y);
        world.Step();
        Assert.AreEqual(Vector3.UnitY, body.LinearVelocity);
        Assert.AreEqual(Vector3.Zero, body.Position);

        world.Gravity = Vector3.Zero;
        Advance(world, 4);
        Assert.AreEqual(Vector3.UnitY, body.LinearVelocity);
        Assert.AreEqual(Vector3.UnitY, body.Position);
    }

    [TestMethod]
    [DataRow(32)]
    [DataRow(200)]
    public void EnablingGravityReachesIdleBodiesBeforeAndAfterSleep(int idleSteps)
    {
        using var world = new PhysicsWorld(TimeSpan.FromMilliseconds(125));
        var free = world.CreateDynamicBody(1, 1);
        var first = world.CreateDynamicBody(1, new SphereShape(1), 5 * Vector3.UnitX);
        var second = world.CreateDynamicBody(2, 1, 7 * Vector3.UnitX);
        world.CreateWeld(first, second);
        Advance(world, idleSteps);

        world.Gravity = -8 * Vector3.UnitY;
        world.Step();

        Assert.AreEqual(-1f, free.LinearVelocity.Y);
        Assert.AreEqual(-1f, first.LinearVelocity.Y, 0.0001f);
        Assert.AreEqual(-1f, second.LinearVelocity.Y, 0.0001f);
        Assert.AreEqual(-0.125f, first.Position.Y, 0.0001f);
    }

    [TestMethod]
    public void ABodyFallsOntoTheFloorAndLiftsOffWhenGravityReverses()
    {
        using var world = new PhysicsWorld(TimeSpan.FromMilliseconds(10)) { Gravity = -10 * Vector3.UnitY };
        var floor = world.CreateKinematicBody(new Vector3(0, -0.5f, 0), new BoxShape(8, 1, 8));
        var ball = world.CreateDynamicBody(1, new SphereShape(0.5f), 3 * Vector3.UnitY);
        Advance(world, 200);
        Assert.AreEqual(0.5f, ball.Position.Y, 0.001f);
        Assert.AreEqual(0f, ball.LinearVelocity.Y, 0.001f);
        Assert.AreEqual(ContactPhase.Persisted, world.ContactEvents.Single().Phase);

        world.Gravity = -world.Gravity;
        Assert.AreEqual(ContactPhase.Persisted, world.ContactEvents.Single().Phase);
        Advance(world, 10);
        Assert.IsEmpty(world.Contacts);
        Assert.IsGreaterThan(0.55f, ball.Position.Y);
        Assert.AreEqual(1f, ball.LinearVelocity.Y, 0.001f);
        Assert.AreEqual(-0.5f, floor.Position.Y);
    }

    [TestMethod]
    public void AJointSupportsAWeightUntilReleased()
    {
        using var world = new PhysicsWorld(TimeSpan.FromMilliseconds(10)) { Gravity = -10 * Vector3.UnitY };
        var pivot = world.CreateKinematicBody();
        var weight = world.CreateDynamicBody(3, 1, -2 * Vector3.UnitY);
        var link = world.CreateDistanceConstraint(pivot, weight, 2);
        Advance(world, 100);
        Assert.AreEqual(-2f, weight.Position.Y, 0.002f);
        Assert.AreEqual(0f, weight.LinearVelocity.Y, 0.001f);
        Assert.AreEqual(Vector3.Zero, pivot.Position);

        Assert.IsTrue(world.RemoveConstraint(link));
        Advance(world, 10);
        Assert.AreEqual(-1f, weight.LinearVelocity.Y, 0.001f);
        Assert.IsLessThan(-2.05f, weight.Position.Y);
    }

    [TestMethod]
    public void InvalidGravityCannotReplaceThePreviousSetting()
    {
        using var world = new PhysicsWorld(TimeSpan.FromSeconds(2)) { Gravity = Vector3.UnitY };
        var body = world.CreateDynamicBody(1, 1);
        foreach (var invalid in new[]
        {
            new Vector3(float.NaN, 0, 0), new Vector3(0, float.PositiveInfinity, 0),
            new Vector3(0, 0, float.NegativeInfinity), new Vector3(float.MaxValue, 0, 0)
        })
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => world.Gravity = invalid);

        Assert.AreEqual(Vector3.UnitY, world.Gravity);
        Assert.AreEqual(0L, world.StepCount);
        world.Step();
        Assert.AreEqual(2 * Vector3.UnitY, body.LinearVelocity);
        world.Dispose();
        Assert.ThrowsExactly<ObjectDisposedException>(() => world.Gravity = Vector3.Zero);
    }

    private static void Advance(PhysicsWorld world, int steps)
    {
        for (int i = 0; i < steps; i++)
            world.Step();
    }
}
