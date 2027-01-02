using System.Numerics;
using Divine.Engine.Astronomy;
using Divine.Engine.Physics;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Divine.Engine.Tests;

[TestClass]
public sealed class PhysicsOriginTests
{
    private static PhysicsWorld CreateWorld() => new(TimeSpan.FromMilliseconds(10));

    [TestMethod]
    public void ShiftKeepsBodyStateAndRefreshesRaycastsBeforeTheNextStep()
    {
        var site = new WorldPosition(150_000_000_000, 0, 0);
        var origin = new FloatingOrigin(128, site);
        using var world = CreateWorld();
        var ball = world.CreateDynamicBody(2, new SphereShape(1), new Vector3(130, 4, -7));
        ball.Orientation = Quaternion.CreateFromAxisAngle(Vector3.UnitX, 0.6f);
        ball.LinearVelocity = new Vector3(-3, 0.25f, 1);
        ball.AngularVelocity = Vector3.UnitZ;
        var orientation = ball.Orientation;
        var absolute = origin.ToWorld(ball.Position);
        var shift = origin.Follow(site + new Vector3d(128, 4, -7))!.Value;
        world.ShiftOrigin(shift.Displacement.ToVector3());

        Assert.AreEqual(absolute, origin.ToWorld(ball.Position));
        Assert.AreEqual(orientation, ball.Orientation);
        Assert.AreEqual(new Vector3(-3, 0.25f, 1), ball.LinearVelocity);
        Assert.AreEqual(Vector3.UnitZ, ball.AngularVelocity);
        Assert.AreEqual(0L, world.StepCount);
        Assert.IsTrue(world.Raycast(Vector3.Zero, Vector3.UnitX, 5, out var hit));
        Assert.AreSame(ball, hit.Body);
        Assert.AreEqual(Vector3.UnitX, hit.Position);
        Assert.IsFalse(world.Raycast(new Vector3(128, 4, -7), Vector3.UnitX, 5, out _));
    }

    [TestMethod]
    public void MovingAllBodiesPreservesJointAndRelativeMotion()
    {
        using var world = CreateWorld();
        var anchor = world.CreateKinematicBody(new Vector3(0, -128, 0));
        var body = world.CreateDynamicBody(1, 1, anchor.Position + 2 * Vector3.UnitX);
        var joint = world.CreateWeld(anchor, body);
        world.ShiftOrigin(anchor.Position);
        Assert.AreEqual(Vector3.Zero, anchor.Position);
        Assert.AreEqual(2 * Vector3.UnitX, body.Position);
        world.Step();
        Assert.IsTrue(joint.IsAlive);
        Assert.AreEqual(2 * Vector3.UnitX, body.Position);
        Assert.AreEqual(Vector3.Zero, body.LinearVelocity);
    }

    [TestMethod]
    public void ContactGeometryAndPairHistoryFollowEveryShift()
    {
        using var world = CreateWorld();
        var sphere = new SphereShape(1);
        var ball = world.CreateDynamicBody(1, sphere, 1.8f * Vector3.UnitY);
        world.CreateKinematicBody(Vector3.Zero, sphere);
        world.Step();
        var first = world.Contacts.Single();
        var offset = new Vector3(-64, 0, 128);
        world.ShiftOrigin(offset);
        var moved = first with { Position = first.Position - offset };
        Assert.AreEqual(moved, world.Contacts.Single());
        Assert.AreEqual(new ContactEvent(ContactPhase.Began, moved), world.ContactEvents.Single());
        var lines = new List<PhysicsDebugLine>();
        world.CollectDebugLines(lines, PhysicsDebugLayer.Contact);
        Assert.AreEqual(moved.Position, lines.Single().Start);

        world.Step();
        Assert.AreEqual(ContactPhase.Persisted, world.ContactEvents.Single().Phase);
        var last = world.Contacts.Single();
        world.ShiftOrigin(-offset);
        ball.Position = 5 * Vector3.UnitY;
        world.Step();
        Assert.IsEmpty(world.Contacts);
        var ended = new ContactEvent(ContactPhase.Ended, last with { Position = last.Position + offset });
        Assert.AreEqual(ended, world.ContactEvents.Single());
        world.ShiftOrigin(offset);
        Assert.AreEqual(new ContactEvent(ContactPhase.Ended, last), world.ContactEvents.Single());
        world.Step();
        Assert.IsEmpty(world.ContactEvents);
    }

    [TestMethod]
    public void InvalidTranslationCannotMoveOnlyPartOfTheWorld()
    {
        using var world = CreateWorld();
        var first = world.CreateKinematicBody(Vector3.One);
        var extreme = world.CreateKinematicBody(new Vector3(float.MaxValue, 0, 0));
        world.ShiftOrigin(Vector3.Zero);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => world.ShiftOrigin(new Vector3(float.NaN)));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => world.ShiftOrigin(-extreme.Position));
        Assert.AreEqual(Vector3.One, first.Position);
        Assert.AreEqual(float.MaxValue, extreme.Position.X);
        world.Dispose();
        Assert.ThrowsExactly<ObjectDisposedException>(() => world.ShiftOrigin(Vector3.Zero));
    }
}
