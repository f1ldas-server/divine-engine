using System.Numerics;
using BepuPhysics;
using BepuPhysics.Collidables;
using Divine.Engine.Physics;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Divine.Engine.Tests;

[TestClass]
public sealed class PhysicsWorldTests
{
    [TestMethod]
    public void StepDurationMustBePositive()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new PhysicsWorld(TimeSpan.Zero));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new PhysicsWorld(TimeSpan.FromTicks(-1)));
    }

    [TestMethod]
    public void EmptyWorldCountsOnlyExplicitSteps()
    {
        var interval = TimeSpan.FromMilliseconds(10);
        using var world = new PhysicsWorld(interval);
        Assert.AreEqual(interval, world.StepDuration);
        Assert.AreEqual(0L, world.StepCount);

        for (int i = 0; i < 100; i++)
            world.Step();

        Assert.AreEqual(100L, world.StepCount);
    }

    [TestMethod]
    public void StepAdvancesBepuByTheConfiguredNumberOfSeconds()
    {
        using var world = new PhysicsWorld(TimeSpan.FromMilliseconds(125));
        var velocity = new Vector3(4, -2, 1);
        var body = AddSphere(world, Vector3.Zero, velocity);

        world.Step();
        Assert.AreEqual(velocity * 0.125f, body.Pose.Position);
        world.Step();
        Assert.AreEqual(velocity * 0.25f, body.Pose.Position);
        Assert.AreEqual(velocity, body.Velocity.Linear);
    }

    [TestMethod]
    public void BepuResolvesHeadOnImpact()
    {
        using var world = new PhysicsWorld(TimeSpan.FromMilliseconds(10));
        var left = AddSphere(world, -Vector3.UnitX, Vector3.UnitX);
        var right = AddSphere(world, Vector3.UnitX, -Vector3.UnitX);

        for (int i = 0; i < 100; i++)
            world.Step();

        Assert.IsGreaterThan(0.99f, right.Pose.Position.X - left.Pose.Position.X);
        Assert.IsGreaterThan(-0.75f, left.Pose.Position.X);
        Assert.IsLessThan(0.75f, right.Pose.Position.X);
    }

    [TestMethod]
    public void SteppingAndDisposingOneWorldLeavesAnotherUsable()
    {
        using var second = new PhysicsWorld(TimeSpan.FromMilliseconds(250));
        var body = AddSphere(second, Vector3.Zero, Vector3.UnitX);
        using (var first = new PhysicsWorld(TimeSpan.FromMilliseconds(10)))
        {
            AddSphere(first, Vector3.Zero, Vector3.UnitY);
            first.Step();
            Assert.AreEqual(0L, second.StepCount);
            Assert.AreEqual(Vector3.Zero, body.Pose.Position);
        }

        second.Step();
        Assert.AreEqual(0.25f, body.Pose.Position.X);
    }

    [TestMethod]
    public void DisposalIsRepeatableAndPreventsFurtherSteps()
    {
        using var world = new PhysicsWorld(TimeSpan.FromMilliseconds(10));
        world.Step();
        world.Dispose();
        world.Dispose();
        Assert.ThrowsExactly<ObjectDisposedException>(() => world.Step());
        Assert.AreEqual(1L, world.StepCount);
    }

    // Keep the backend fixture private until the engine has a public rigid body API.
    private static BodyReference AddSphere(PhysicsWorld world, Vector3 position, Vector3 velocity)
    {
        var simulation = world.Simulation;
        var sphere = new Sphere(0.5f);
        var handle = simulation.Bodies.Add(BodyDescription.CreateDynamic(
            new RigidPose(position), new BodyVelocity(velocity), sphere.ComputeInertia(1),
            new CollidableDescription(simulation.Shapes.Add(sphere), 0.1f), new BodyActivityDescription(0.01f)));
        return simulation.Bodies.GetBodyReference(handle);
    }
}
