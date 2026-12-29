using System.Numerics;
using Divine.Engine.Physics;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Divine.Engine.Tests;

[TestClass]
public sealed class PhysicsDebugTests
{
    private static PhysicsWorld CreateWorld() => new(TimeSpan.FromMilliseconds(10));

    [TestMethod]
    public void RotatedWireframesUseWorldPosesAndFullShapeDimensions()
    {
        using var world = CreateWorld();
        var center = new Vector3(3, -5, 1);
        var lines = new List<PhysicsDebugLine>();
        void Check(CollisionShape shape, Vector3 halfSize, int edges)
        {
            var body = world.CreateKinematicBody(center, shape);
            body.Orientation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2);
            world.CollectDebugLines(lines, PhysicsDebugLayer.Kinematic);
            Assert.HasCount(edges, lines);
            var extent = Vector3.Zero;
            foreach (var line in lines)
            {
                Assert.AreEqual(PhysicsDebugLayer.Kinematic, line.Layer);
                Assert.AreNotEqual(line.Start, line.End);
                extent = Vector3.Max(extent, Vector3.Abs(line.Start - center));
                extent = Vector3.Max(extent, Vector3.Abs(line.End - center));
            }
            Assert.AreEqual(0f, Vector3.Distance(halfSize, extent), 1e-5f);
            Assert.IsTrue(world.RemoveBody(body));
        }

        Check(new BoxShape(2, 4, 6), new Vector3(2, 1, 3), 12);
        Check(new SphereShape(2), new Vector3(2), 96);
        Check(new CylinderShape(1, 4), new Vector3(2, 1, 1), 68);
        Check(new CapsuleShape(1, 4), new Vector3(3, 1, 1), 132);
        Assert.AreEqual(0L, world.StepCount);
    }

    [TestMethod]
    public void FiltersReplaceTheBufferAndIncludeShapelessBodies()
    {
        using var world = CreateWorld();
        var body = world.CreateDynamicBody(2, 1, Vector3.UnitX);
        body.LinearVelocity = 5 * Vector3.UnitY;
        world.CreateKinematicBody();
        var lines = new List<PhysicsDebugLine>();
        world.CollectDebugLines(lines);
        Assert.HasCount(7, lines);
        world.CollectDebugLines(lines, PhysicsDebugLayer.Dynamic);
        Assert.HasCount(3, lines);
        world.CollectDebugLines(lines, PhysicsDebugLayer.Velocity);
        Assert.AreEqual(new PhysicsDebugLine(Vector3.UnitX, new Vector3(1, 0.5f, 0),
            PhysicsDebugLayer.Velocity), lines.Single());
        world.CollectDebugLines(lines, PhysicsDebugLayer.None);
        Assert.IsEmpty(lines);
        Assert.AreEqual(Vector3.UnitX, body.Position);
        Assert.AreEqual(5 * Vector3.UnitY, body.LinearVelocity);
    }

    [TestMethod]
    public void EachJointAppearsOnceAndDetachedEndpointsDisappear()
    {
        using var world = CreateWorld();
        var a = world.CreateKinematicBody();
        var b = world.CreateDynamicBody(1, 1, Vector3.UnitX);
        var c = world.CreateDynamicBody(1, 1, Vector3.UnitY);
        var joint = world.CreateWeld(a, b);
        world.CreateDistanceConstraint(b, c, 2);
        var lines = new List<PhysicsDebugLine>();
        world.CollectDebugLines(lines, PhysicsDebugLayer.Constraint);
        Assert.HasCount(2, lines);
        world.RemoveConstraint(joint);
        b.Position = Vector3.UnitZ;
        world.CollectDebugLines(lines, PhysicsDebugLayer.Constraint);
        Assert.AreEqual(new PhysicsDebugLine(b.Position, c.Position, PhysicsDebugLayer.Constraint), lines.Single());
        world.RemoveBody(b);
        world.CreateDynamicBody(1, 1);
        world.CollectDebugLines(lines, PhysicsDebugLayer.Constraint);
        Assert.IsEmpty(lines);
    }

    [TestMethod]
    public void ContactNormalsFollowPublishedPointsAndIgnoreRemovedBodies()
    {
        using var world = CreateWorld();
        var shape = new SphereShape(1);
        var floor = world.CreateKinematicBody(Vector3.Zero, shape);
        world.CreateDynamicBody(1, shape, 2 * Vector3.UnitY);
        world.Step();
        var point = world.Contacts.Single();
        var lines = new List<PhysicsDebugLine>();
        world.CollectDebugLines(lines, PhysicsDebugLayer.Contact);
        Assert.AreEqual(new PhysicsDebugLine(point.Position, point.Position + point.Normal,
            PhysicsDebugLayer.Contact), lines.Single());
        Assert.AreEqual(ContactPhase.Began, world.ContactEvents.Single().Phase);
        world.RemoveBody(floor);
        world.CollectDebugLines(lines, PhysicsDebugLayer.Contact);
        Assert.IsEmpty(lines);
        Assert.AreEqual(point, world.Contacts.Single());
        world.Step();
        Assert.AreEqual(ContactPhase.Ended, world.ContactEvents.Single().Phase);
    }

    [TestMethod]
    public void InspectingASleepingBodyDoesNotWakeItOrAdvanceTime()
    {
        using var world = CreateWorld();
        var body = world.CreateDynamicBody(1, 1);
        for (int i = 0; i < 200; i++)
            world.Step();
        var lines = new List<PhysicsDebugLine>();
        world.CollectDebugLines(lines);
        world.CollectDebugLines(lines, PhysicsDebugLayer.Sleeping);
        Assert.HasCount(3, lines);
        Assert.AreEqual(200L, world.StepCount);
        body.ApplyLinearImpulse(Vector3.UnitX);
        world.CollectDebugLines(lines, PhysicsDebugLayer.Sleeping);
        Assert.IsEmpty(lines);
    }

    [TestMethod]
    public void CapturedLinesSurvivePoseChangesAndDisposal()
    {
        using var world = CreateWorld();
        var body = world.CreateDynamicBody(1, 1);
        var lines = new List<PhysicsDebugLine>();
        Assert.ThrowsExactly<ArgumentNullException>(() => world.CollectDebugLines(null!));
        world.CollectDebugLines(lines);
        body.Position = new Vector3(10);
        world.Dispose();
        Assert.ThrowsExactly<ObjectDisposedException>(() => world.CollectDebugLines(lines));
        Assert.HasCount(3, lines);
        foreach (var line in lines)
            Assert.AreEqual(Vector3.Zero, line.Start + line.End);
    }
}
