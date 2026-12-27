using System.Numerics;
using Divine.Engine.Physics;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Divine.Engine.Tests;

[TestClass]
public sealed class PhysicsConstraintTests
{
    private static PhysicsWorld CreateWorld() => new(TimeSpan.FromMilliseconds(10));

    [TestMethod]
    public void DistanceCorrectsAnErrorAndReleasesBothBodiesOnRemoval()
    {
        using var world = CreateWorld();
        var a = world.CreateDynamicBody(1, 1, -2 * Vector3.UnitX);
        var b = world.CreateDynamicBody(1, 1, 2 * Vector3.UnitX);
        var link = world.CreateDistanceConstraint(a, b, 2);
        Assert.AreEqual(ConstraintKind.Distance, link.Kind);
        Assert.AreSame(a, link.BodyA);
        Assert.AreSame(b, link.BodyB);
        Assert.IsTrue(link.IsAlive);
        Assert.AreEqual(1, world.ConstraintCount);
        Assert.AreEqual(0L, world.StepCount);
        Advance(world, 60);
        Assert.AreEqual(-1f, a.Position.X, 0.001f);
        Assert.AreEqual(1f, b.Position.X, 0.001f);
        b.ApplyLinearImpulse(2 * Vector3.UnitX);
        Advance(world, 50);
        Assert.AreEqual(2f, Vector3.Distance(a.Position, b.Position), 0.001f);
        Assert.AreEqual(1f, a.LinearVelocity.X, 0.001f);

        Assert.IsTrue(world.RemoveConstraint(link));
        Assert.IsFalse(link.IsAlive);
        Assert.IsFalse(world.RemoveConstraint(link));
        Assert.AreEqual(0, world.ConstraintCount);
        b.ApplyLinearImpulse(Vector3.UnitX);
        Advance(world, 50);
        Assert.AreEqual(2.5f, Vector3.Distance(a.Position, b.Position), 0.001f);
    }

    [TestMethod]
    public void DistanceLimitAllowsSlackAndStopsMotionAtEitherEnd()
    {
        using var world = CreateWorld();
        var pivot = world.CreateKinematicBody();
        var body = world.CreateDynamicBody(1, 1, 2 * Vector3.UnitZ);
        var limit = world.CreateDistanceLimit(pivot, body, 1, 3);
        Assert.AreEqual(ConstraintKind.DistanceLimit, limit.Kind);
        body.LinearVelocity = Vector3.UnitZ;
        Advance(world, 50);
        Assert.AreEqual(2.5f, body.Position.Z, 0.001f);
        Assert.AreEqual(1f, body.LinearVelocity.Z, 0.001f);
        Advance(world, 55);
        Assert.AreEqual(3f, body.Position.Z, 0.01f);
        body.LinearVelocity = -2 * Vector3.UnitZ;
        Advance(world, 105);
        Assert.AreEqual(1f, body.Position.Z, 0.01f);
    }

    [TestMethod]
    public void BallSocketKeepsAnOffsetAnchorTogetherDuringRotation()
    {
        using var world = CreateWorld();
        var origin = new Vector3(3, -1, 2);
        var pivot = world.CreateKinematicBody(origin);
        var body = world.CreateDynamicBody(1, 1, origin + Vector3.UnitX);
        body.Orientation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2);
        var socket = world.CreateBallSocket(pivot, body, origin);
        Assert.AreEqual(ConstraintKind.BallSocket, socket.Kind);
        body.ApplyLinearImpulse(2 * Vector3.UnitY);
        Advance(world, 100);
        var anchor = body.Position + Vector3.Transform(Vector3.UnitY, body.Orientation);
        Assert.AreEqual(0f, Vector3.Distance(origin, anchor), 0.003f);
        Assert.IsGreaterThan(0.5f, body.Position.Y - origin.Y);
        Assert.AreEqual(origin, pivot.Position);
    }

    [TestMethod]
    public void HingeUsesAWorldAxisEvenWhenBodiesStartRotated()
    {
        using var world = CreateWorld();
        var pivot = world.CreateKinematicBody();
        pivot.Orientation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, 0.4f);
        var door = world.CreateDynamicBody(1, 1, Vector3.UnitX);
        door.Orientation = Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI / 2);
        var hinge = world.CreateHinge(pivot, door, Vector3.Zero, 7 * Vector3.UnitZ);
        Assert.AreEqual(ConstraintKind.Hinge, hinge.Kind);
        door.ApplyAngularImpulse(new Vector3(2, 1, 2));
        Advance(world, 75);
        Assert.IsGreaterThan(0.5f, door.Position.Y);
        Assert.AreEqual(0f, door.Position.Z, 0.001f);
        Assert.AreEqual(0f, door.AngularVelocity.X, 0.001f);
        Assert.AreEqual(0f, door.AngularVelocity.Y, 0.001f);
        Assert.IsGreaterThan(0.5f, door.AngularVelocity.Z);
        var anchor = door.Position + Vector3.Transform(-Vector3.UnitX, door.Orientation);
        Assert.AreEqual(0f, anchor.Length(), 0.003f);
    }

    [TestMethod]
    public void WeldFollowsTranslationAndRotationWithTheOriginalRelativePose()
    {
        using var world = CreateWorld();
        var carrier = world.CreateKinematicBody(new Vector3(3, 1, 0));
        carrier.Orientation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, 0.6f);
        var part = world.CreateDynamicBody(1, 1, carrier.Position + Vector3.UnitZ);
        part.Orientation = Quaternion.CreateFromAxisAngle(Vector3.UnitX, 0.9f);
        var local = Quaternion.Conjugate(carrier.Orientation);
        var offset = Vector3.Transform(part.Position - carrier.Position, local);
        var rotation = local * part.Orientation;
        var weld = world.CreateWeld(carrier, part);
        Assert.AreEqual(ConstraintKind.Weld, weld.Kind);
        carrier.LinearVelocity = 2 * Vector3.UnitX;
        carrier.AngularVelocity = Vector3.UnitY;
        part.ApplyAngularImpulse(Vector3.UnitZ);
        Advance(world, 100);
        var target = carrier.Position + Vector3.Transform(offset, carrier.Orientation);
        Assert.AreEqual(0f, Vector3.Distance(target, part.Position), 0.003f);
        Assert.AreEqual(1f, MathF.Abs(Quaternion.Dot(carrier.Orientation * rotation, part.Orientation)), 1e-5f);
    }

    [TestMethod]
    public void RemovingABodyReleasesOnlyItsJointsAndReusedHandlesStayIndependent()
    {
        using var world = CreateWorld();
        var a = world.CreateKinematicBody();
        var b = world.CreateDynamicBody(1, 1, Vector3.UnitX);
        var c = world.CreateDynamicBody(1, 1, 2 * Vector3.UnitX);
        var d = world.CreateDynamicBody(1, 1, 3 * Vector3.UnitX);
        var ab = world.CreateDistanceConstraint(a, b, 1);
        var bc = world.CreateDistanceConstraint(b, c, 1);
        var cd = world.CreateDistanceConstraint(c, d, 1);
        Advance(world, 200);
        Assert.IsTrue(world.RemoveBody(b));
        Assert.IsFalse(ab.IsAlive);
        Assert.IsFalse(bc.IsAlive);
        Assert.IsTrue(cd.IsAlive);
        Assert.AreEqual(1, world.ConstraintCount);
        var replacement = world.CreateDynamicBody(1, 1, Vector3.UnitX);
        var fresh = world.CreateWeld(a, replacement);
        Assert.IsFalse(world.RemoveConstraint(ab));
        Assert.IsFalse(world.RemoveConstraint(bc));
        Assert.IsFalse(world.RemoveBody(b));
        Assert.AreEqual(2, world.ConstraintCount);
        replacement.ApplyLinearImpulse(4 * Vector3.UnitY);
        Advance(world, 50);
        Assert.AreEqual(0f, replacement.Position.Y, 0.001f);
        Assert.IsTrue(fresh.IsAlive);
        Assert.IsTrue(world.RemoveConstraint(cd));
    }

    [TestMethod]
    public void ShapedBodiesKeepCollisionAndRaycastBehavior()
    {
        using var world = CreateWorld();
        var shape = new SphereShape(1);
        var a = world.CreateKinematicBody(Vector3.Zero, shape);
        var b = world.CreateDynamicBody(1, shape, 2 * Vector3.UnitX);
        var joint = world.CreateWeld(a, b);
        world.Step();
        Assert.AreEqual(ContactPhase.Began, world.ContactEvents.Single().Phase);
        Assert.HasCount(2, world.RaycastAll(-3 * Vector3.UnitX, Vector3.UnitX, 8));
        Assert.AreEqual(1, world.ConstraintCount);
        Assert.IsTrue(world.RemoveBody(a));
        world.Step();
        Assert.AreEqual(ContactPhase.Ended, world.ContactEvents.Single().Phase);
        Assert.IsFalse(joint.IsAlive);
        Assert.AreSame(b, world.RaycastAll(-3 * Vector3.UnitX, Vector3.UnitX, 8).Single().Body);
    }

    [TestMethod]
    public void InvalidPairsAndForeignConstraintsLeaveWorldsUnchanged()
    {
        using var world = CreateWorld();
        using var other = CreateWorld();
        var a = world.CreateKinematicBody();
        var b = world.CreateKinematicBody(Vector3.UnitX);
        var moving = world.CreateDynamicBody(1, 1);
        var foreign = other.CreateDynamicBody(1, 1);
        var joint = world.CreateWeld(a, moving);
        Assert.ThrowsExactly<ArgumentNullException>(() => world.CreateWeld(null!, moving));
        Assert.ThrowsExactly<ArgumentNullException>(() => world.CreateWeld(moving, null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => world.RemoveConstraint(null!));
        Assert.ThrowsExactly<ArgumentException>(() => world.CreateWeld(a, b));
        Assert.ThrowsExactly<ArgumentException>(() => world.CreateWeld(moving, moving));
        Assert.ThrowsExactly<ArgumentException>(() => world.CreateWeld(moving, foreign));
        Assert.IsFalse(other.RemoveConstraint(joint));
        Assert.IsFalse(other.RemoveBody(moving));
        Assert.IsTrue(world.RemoveBody(b));
        Assert.ThrowsExactly<ArgumentException>(() => world.CreateWeld(b, moving));
        Assert.IsTrue(joint.IsAlive);
        Assert.AreEqual(1, world.ConstraintCount);
        Assert.AreEqual(0, other.ConstraintCount);
    }

    [TestMethod]
    public void InvalidSettingsAreRejectedBeforeAddingAJoint()
    {
        using var world = CreateWorld();
        var a = world.CreateKinematicBody();
        var b = world.CreateDynamicBody(1, 1, Vector3.UnitX);
        foreach (float invalid in new[] { -1f, 0f, float.NaN, float.PositiveInfinity })
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => world.CreateDistanceConstraint(a, b, invalid));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => world.CreateDistanceLimit(a, b, -1, 3));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => world.CreateDistanceLimit(a, b, 1, 1));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => world.CreateDistanceLimit(a, b, 1, float.NaN));
        var invalidVector = new Vector3(0, float.NaN, 1);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => world.CreateBallSocket(a, b, invalidVector));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => world.CreateHinge(a, b, Vector3.Zero, invalidVector));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => world.CreateHinge(a, b, Vector3.Zero, Vector3.Zero));
        Assert.AreEqual(0, world.ConstraintCount);
        world.Step();
        Assert.AreEqual(Vector3.UnitX, b.Position);
    }

    [TestMethod]
    public void DisposalInvalidatesEveryJointAndPreventsFurtherOperations()
    {
        using var world = CreateWorld();
        var a = world.CreateKinematicBody();
        var b = world.CreateDynamicBody(1, 1, Vector3.UnitX);
        var joint = world.CreateDistanceLimit(a, b, 0, 2);
        world.Dispose();
        Assert.IsFalse(joint.IsAlive);
        Assert.AreEqual(0, world.ConstraintCount);
        Assert.ThrowsExactly<ObjectDisposedException>(() => world.RemoveConstraint(joint));
        Assert.ThrowsExactly<ObjectDisposedException>(() => world.CreateWeld(a, b));
    }

    private static void Advance(PhysicsWorld world, int steps)
    {
        for (int i = 0; i < steps; i++)
            world.Step();
    }
}
