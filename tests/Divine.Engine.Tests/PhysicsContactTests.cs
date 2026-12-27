using System.Numerics;
using Divine.Engine.Physics;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Divine.Engine.Tests;

[TestClass]
public sealed class PhysicsContactTests
{
    private static readonly SphereShape Sphere = new(1);
    private static PhysicsWorld CreateWorld() => new(TimeSpan.FromMilliseconds(10));

    [TestMethod]
    public void ContactGeometryUsesWorldCoordinatesAndNormalFromAToB()
    {
        using var world = CreateWorld();
        var origin = new Vector3(11, -7, 3);
        var left = world.CreateKinematicBody(origin, Sphere);
        var right = world.CreateDynamicBody(1, Sphere, origin + 1.75f * Vector3.UnitX);
        Assert.IsEmpty(world.Contacts);
        Assert.IsEmpty(world.ContactEvents);

        world.Step();
        var point = world.Contacts.Single();
        Assert.AreSame(left, point.BodyA);
        Assert.AreSame(right, point.BodyB);
        Assert.AreEqual(Vector3.UnitX, point.Normal);
        Assert.AreEqual(0.25f, point.PenetrationDepth, 1e-5f);
        Assert.AreEqual(origin + 0.875f * Vector3.UnitX, point.Position);
        Assert.AreEqual(new ContactEvent(ContactPhase.Began, point), world.ContactEvents.Single());
    }

    [TestMethod]
    public void PairBeginsPersistsEndsOnceAndCanBeginAgain()
    {
        using var world = CreateWorld();
        var ball = world.CreateDynamicBody(1, Sphere, 1.8f * Vector3.UnitY);
        var other = world.CreateKinematicBody(Vector3.Zero, Sphere);
        world.Step();
        var first = world.ContactEvents.Single();
        Assert.AreEqual(ContactPhase.Began, first.Phase);
        Assert.AreSame(ball, first.Contact.BodyA);
        Assert.AreSame(other, first.Contact.BodyB);
        Assert.AreEqual(-1f, first.Contact.Normal.Y, 1e-5f);

        world.Step();
        var second = world.ContactEvents.Single();
        Assert.AreEqual(ContactPhase.Persisted, second.Phase);
        Assert.IsLessThan(first.Contact.PenetrationDepth, second.Contact.PenetrationDepth);

        ball.Position = 5 * Vector3.UnitY;
        Assert.AreEqual(second.Contact, world.Contacts.Single());
        world.Step();
        Assert.IsEmpty(world.Contacts);
        Assert.AreEqual(new ContactEvent(ContactPhase.Ended, second.Contact), world.ContactEvents.Single());
        world.Step();
        Assert.IsEmpty(world.ContactEvents);
        ball.Position = 1.9f * Vector3.UnitY;
        world.Step();
        Assert.AreEqual(ContactPhase.Began, world.ContactEvents.Single().Phase);
    }

    [TestMethod]
    public void DetectionMarginDoesNotTurnASmallGapIntoContact()
    {
        using var world = CreateWorld();
        world.CreateKinematicBody(Vector3.Zero, Sphere);
        var ball = world.CreateDynamicBody(1, Sphere, 2.000004f * Vector3.UnitZ);
        world.Step();
        Assert.IsEmpty(world.Contacts);
        Assert.IsEmpty(world.ContactEvents);
        ball.Position = 2 * Vector3.UnitZ;
        world.Step();
        Assert.AreEqual(ContactPhase.Began, world.ContactEvents.Single().Phase);
    }

    [TestMethod]
    public void RestingAtZeroDepthMaintainsOneContinuousContact()
    {
        using var world = CreateWorld();
        var anchor = world.CreateKinematicBody(Vector3.Zero, Sphere);
        world.CreateDynamicBody(1, Sphere, 2 * Vector3.UnitX);
        world.Step();
        Assert.AreEqual(ContactPhase.Began, world.ContactEvents.Single().Phase);
        for (int step = 0; step < 200; step++)
        {
            world.Step();
            Assert.AreEqual(ContactPhase.Persisted, world.ContactEvents.Single().Phase, $"Step {step + 2}");
            Assert.AreEqual(0f, world.Contacts.Single().PenetrationDepth);
        }
        anchor.Position = -Vector3.UnitX;
        world.Step();
        Assert.IsEmpty(world.Contacts);
        Assert.AreEqual(ContactPhase.Ended, world.ContactEvents.Single().Phase);
    }

    [TestMethod]
    public void BoxFaceReportsMultiplePointsAndOneEventWithTheDeepestPoint()
    {
        using var world = CreateWorld();
        world.CreateKinematicBody(-0.5f * Vector3.UnitY, new BoxShape(8, 1, 8));
        var box = world.CreateDynamicBody(1, new BoxShape(2, 2, 2), 0.9f * Vector3.UnitY);
        box.Orientation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 0.04f);
        world.Step();

        Assert.IsGreaterThan(1, world.Contacts.Count);
        var impact = world.ContactEvents.Single();
        Assert.AreEqual(ContactPhase.Began, impact.Phase);
        Assert.AreEqual(world.Contacts.Max(p => p.PenetrationDepth), impact.Contact.PenetrationDepth);
        Assert.IsGreaterThan(world.Contacts.Min(p => p.PenetrationDepth), impact.Contact.PenetrationDepth);
        foreach (var point in world.Contacts)
        {
            Assert.AreSame(box, point.BodyB);
            Assert.AreEqual(1f, point.Normal.Y, 1e-5f);
            Assert.IsGreaterThanOrEqualTo(0f, point.PenetrationDepth);
        }
    }

    [TestMethod]
    public void SpeculativeContactIsExcludedUntilTheShapesTouch()
    {
        using var world = CreateWorld();
        world.CreateKinematicBody(Vector3.Zero, Sphere);
        var ball = world.CreateDynamicBody(1, Sphere, 2.125f * Vector3.UnitX);
        ball.LinearVelocity = -25 * Vector3.UnitX;
        world.Step();
        Assert.IsEmpty(world.Contacts);
        Assert.IsEmpty(world.ContactEvents);
        Assert.IsGreaterThan(-25f, ball.LinearVelocity.X);

        world.Step();
        Assert.AreEqual(ContactPhase.Began, world.ContactEvents.Single().Phase);
        Assert.IsGreaterThanOrEqualTo(0f, world.Contacts.Single().PenetrationDepth);
    }

    [TestMethod]
    public void RemovedBodyEndsSeparatelyFromItsReplacement()
    {
        using var world = CreateWorld();
        var anchor = world.CreateKinematicBody(Vector3.Zero, Sphere);
        var original = world.CreateDynamicBody(1, Sphere, Vector3.UnitZ);
        world.Step();
        var old = world.Contacts.Single();
        Assert.IsTrue(world.RemoveBody(original));
        var replacement = world.CreateDynamicBody(1, Sphere, Vector3.UnitZ);
        Assert.AreEqual(old, world.Contacts.Single());
        Assert.IsFalse(old.BodyB.IsAlive);
        world.Step();
        Assert.HasCount(2, world.ContactEvents);
        Assert.AreEqual(old, world.ContactEvents.Single(e => e.Phase == ContactPhase.Ended).Contact);
        var fresh = world.ContactEvents.Single(e => e.Phase == ContactPhase.Began).Contact;
        Assert.AreSame(anchor, fresh.BodyA);
        Assert.AreSame(replacement, fresh.BodyB);
        Assert.AreEqual(fresh, world.Contacts.Single());
    }

    [TestMethod]
    public void ConcurrentPairsAreTrackedIndependently()
    {
        using var world = CreateWorld();
        var middle = world.CreateDynamicBody(1, Sphere);
        var left = world.CreateDynamicBody(1, Sphere, -1.9f * Vector3.UnitX);
        var right = world.CreateDynamicBody(1, Sphere, 1.9f * Vector3.UnitX);
        world.Step();
        Assert.HasCount(2, world.Contacts);
        Assert.HasCount(2, world.ContactEvents);
        foreach (var change in world.ContactEvents)
        {
            Assert.AreEqual(ContactPhase.Began, change.Phase);
            Assert.AreSame(middle, change.Contact.BodyA);
        }

        left.Position = -5 * Vector3.UnitX;
        world.Step();
        Assert.AreSame(right, world.Contacts.Single().BodyB);
        Assert.AreSame(left, world.ContactEvents.Single(e => e.Phase == ContactPhase.Ended).Contact.BodyB);
        Assert.AreSame(right, world.ContactEvents.Single(e => e.Phase == ContactPhase.Persisted).Contact.BodyB);
    }

    [TestMethod]
    public void ShapelessAndKinematicOnlyPairsProduceNoContacts()
    {
        using var world = CreateWorld();
        world.CreateKinematicBody(Vector3.UnitX, Sphere);
        world.CreateKinematicBody(Vector3.Zero, Sphere);
        world.CreateDynamicBody(1, 1);
        world.Step();
        Assert.IsEmpty(world.Contacts);
        Assert.IsEmpty(world.ContactEvents);
    }

    [TestMethod]
    public void ViewsAreReadOnlyAndClearedOnWorldDisposal()
    {
        using var world = CreateWorld();
        using var other = CreateWorld();
        world.CreateDynamicBody(1, Sphere);
        world.CreateDynamicBody(1, Sphere, Vector3.UnitY);
        world.Step();
        other.Step();
        Assert.IsEmpty(other.ContactEvents);
        var contacts = world.Contacts;
        var events = world.ContactEvents;
        var copy = contacts.ToArray();
        Assert.ThrowsExactly<NotSupportedException>(() => ((IList<PhysicsContact>)contacts).Clear());
        Assert.ThrowsExactly<NotSupportedException>(() => ((IList<ContactEvent>)events).Clear());
        world.Dispose();
        Assert.IsEmpty(contacts);
        Assert.IsEmpty(events);
        Assert.IsFalse(copy.Single().BodyA.IsAlive);
        Assert.AreEqual(1f, copy.Single().PenetrationDepth, 1e-5f);
    }
}
