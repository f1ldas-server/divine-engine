using System.Numerics;
using Divine.Engine.Physics;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Divine.Engine.Tests;

[TestClass]
public sealed class RigidBodyTests
{
    [TestMethod]
    public void DynamicBodyRespondsToMassAndInertiaBeforeTheNextStep()
    {
        using var world = new PhysicsWorld(TimeSpan.FromMilliseconds(125));
        var body = world.CreateDynamicBody(2, 4, Vector3.UnitX);
        Assert.IsTrue(body.IsAlive);
        Assert.IsFalse(body.IsKinematic);
        Assert.AreEqual(2f, body.Mass);
        Assert.AreEqual(4f, body.MomentOfInertia);
        Assert.AreEqual(Quaternion.Identity, body.Orientation);
        Assert.AreEqual(Vector3.Zero, body.LinearVelocity);
        Assert.AreEqual(Vector3.Zero, body.AngularVelocity);

        body.ApplyLinearImpulse(new Vector3(8, -4, 0));
        body.ApplyAngularImpulse(8 * Vector3.UnitZ);
        Assert.AreEqual(new Vector3(4, -2, 0), body.LinearVelocity);
        Assert.AreEqual(2 * Vector3.UnitZ, body.AngularVelocity);
        Assert.AreEqual(Vector3.UnitX, body.Position);
        Assert.AreEqual(Quaternion.Identity, body.Orientation);

        world.Step();
        Assert.AreEqual(new Vector3(1.5f, -0.25f, 0), body.Position);
        Assert.AreEqual(1f, body.Orientation.Length(), 1e-5f);
        Assert.AreEqual(0.25f, 2 * MathF.Asin(body.Orientation.Z), 0.002f);
    }

    [TestMethod]
    public void KinematicBodyFollowsPrescribedMotionAndRejectsImpulses()
    {
        using var world = new PhysicsWorld(TimeSpan.FromMilliseconds(250));
        var body = world.CreateKinematicBody(Vector3.UnitY);
        Assert.IsTrue(body.IsKinematic);
        Assert.IsNull(body.Mass);
        Assert.IsNull(body.MomentOfInertia);
        body.LinearVelocity = Vector3.UnitX;
        body.AngularVelocity = Vector3.UnitY;
        Assert.ThrowsExactly<InvalidOperationException>(() => body.ApplyLinearImpulse(Vector3.UnitZ));
        Assert.ThrowsExactly<InvalidOperationException>(() => body.ApplyAngularImpulse(Vector3.UnitZ));

        world.Step();
        Assert.AreEqual(new Vector3(0.25f, 1, 0), body.Position);
        Assert.IsGreaterThan(0f, body.Orientation.Y);
        Assert.AreEqual(Vector3.UnitX, body.LinearVelocity);
        Assert.AreEqual(Vector3.UnitY, body.AngularVelocity);
    }

    [TestMethod]
    public void PoseAndVelocityEditsWorkAfterIdleSteps()
    {
        using var world = new PhysicsWorld(TimeSpan.FromMilliseconds(10));
        var body = world.CreateDynamicBody(1, 1);
        for (int i = 0; i < 100; i++)
            world.Step();

        body.Position = new Vector3(0, 0, 2);
        body.Orientation = new Quaternion(0, 0, 2, 0);
        Assert.AreEqual(new Quaternion(0, 0, 1, 0), body.Orientation);
        body.LinearVelocity = 0.001f * Vector3.UnitX;
        for (int i = 0; i < 200; i++)
            world.Step();
        Assert.AreEqual(0.002f, body.Position.X, 1e-6f);
        Assert.AreEqual(2f, body.Position.Z);
    }

    [TestMethod]
    public void RemovedBodyCannotTargetAReplacementOrAnotherWorld()
    {
        using var world = new PhysicsWorld(TimeSpan.FromMilliseconds(10));
        using var other = new PhysicsWorld(world.StepDuration);
        var original = world.CreateDynamicBody(1, 1);
        var peer = other.CreateKinematicBody();
        Assert.IsFalse(other.RemoveBody(original));
        Assert.IsTrue(world.RemoveBody(original));
        Assert.IsFalse(original.IsAlive);
        Assert.AreEqual(0, world.BodyCount);

        var replacement = world.CreateDynamicBody(1, 1, Vector3.UnitZ);
        Assert.IsFalse(world.RemoveBody(original));
        Assert.ThrowsExactly<ObjectDisposedException>(() => original.Position = Vector3.UnitX);
        Assert.ThrowsExactly<ObjectDisposedException>(() => original.ApplyLinearImpulse(Vector3.UnitX));
        Assert.AreEqual(Vector3.UnitZ, replacement.Position);
        Assert.AreEqual(Vector3.Zero, replacement.LinearVelocity);
        Assert.AreEqual(1, world.BodyCount);
        Assert.AreEqual(1, other.BodyCount);
        Assert.IsTrue(peer.IsAlive);
    }

    [TestMethod]
    public void BodyReferencesSurviveStorageGrowthAndRemovalOfNeighbors()
    {
        using var world = new PhysicsWorld(TimeSpan.FromMilliseconds(250));
        var bodies = new RigidBody[5000];
        for (int i = 0; i < bodies.Length; i++)
            bodies[i] = world.CreateDynamicBody(1, 1, new Vector3(i, 0, 0));
        for (int i = 0; i < bodies.Length; i += 2)
            Assert.IsTrue(world.RemoveBody(bodies[i]));
        for (int i = 1; i < bodies.Length; i += 2)
            bodies[i].LinearVelocity = Vector3.UnitY;

        world.Step();
        Assert.AreEqual(bodies.Length / 2, world.BodyCount);
        for (int i = 1; i < bodies.Length; i += 2)
            Assert.AreEqual(new Vector3(i, 0.25f, 0), bodies[i].Position);
    }

    [TestMethod]
    public void DisposalInvalidatesAllBodyAccess()
    {
        using var world = new PhysicsWorld(TimeSpan.FromMilliseconds(10));
        var body = world.CreateKinematicBody();
        world.Dispose();
        Assert.IsFalse(body.IsAlive);
        Assert.AreEqual(0, world.BodyCount);
        Assert.ThrowsExactly<ObjectDisposedException>(() => _ = body.Position);
        Assert.ThrowsExactly<ObjectDisposedException>(() => body.AngularVelocity = Vector3.UnitY);
        Assert.ThrowsExactly<ObjectDisposedException>(() => world.RemoveBody(body));
        Assert.ThrowsExactly<ObjectDisposedException>(() => world.CreateDynamicBody(1, 1));
        Assert.ThrowsExactly<ObjectDisposedException>(() => world.CreateKinematicBody());
    }

    [TestMethod]
    public void InvalidCreationLeavesTheWorldEmpty()
    {
        using var world = new PhysicsWorld(TimeSpan.FromMilliseconds(10));
        foreach (float invalid in new[] { -1f, 0f, float.NaN, float.PositiveInfinity, float.Epsilon })
        {
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => world.CreateDynamicBody(invalid, 1));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => world.CreateDynamicBody(1, invalid));
        }
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => world.CreateKinematicBody(new Vector3(float.NaN)));
        Assert.ThrowsExactly<ArgumentNullException>(() => world.RemoveBody(null!));
        Assert.AreEqual(0, world.BodyCount);
    }

    [TestMethod]
    public void InvalidEditsAndOverflowingImpulsesPreserveState()
    {
        using var world = new PhysicsWorld(TimeSpan.FromMilliseconds(10));
        var body = world.CreateDynamicBody(0.5f, 0.5f);
        var invalid = new Vector3(0, float.NegativeInfinity, 0);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => body.Position = invalid);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => body.Orientation = default);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => body.Orientation = new Quaternion(1, 0, float.NaN, 0));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => body.LinearVelocity = invalid);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => body.AngularVelocity = invalid);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => body.ApplyAngularImpulse(invalid));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => body.ApplyLinearImpulse(new Vector3(float.MaxValue)));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => body.ApplyAngularImpulse(new Vector3(float.MaxValue)));
        world.Step();
        Assert.AreEqual(Vector3.Zero, body.Position);
        Assert.AreEqual(Quaternion.Identity, body.Orientation);
        Assert.AreEqual(Vector3.Zero, body.LinearVelocity);
        Assert.AreEqual(Vector3.Zero, body.AngularVelocity);
    }
}
