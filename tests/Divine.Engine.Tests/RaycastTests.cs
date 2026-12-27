using System.Numerics;
using Divine.Engine.Physics;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Divine.Engine.Tests;

[TestClass]
public sealed class RaycastTests
{
    private static readonly SphereShape Sphere = new(1);
    private static PhysicsWorld CreateWorld() => new(TimeSpan.FromMilliseconds(10));

    [TestMethod]
    public void AllPrimitivesReturnWorldSpaceSurfaceGeometry()
    {
        Check(new SphereShape(0.75f), 0.75f);
        Check(new BoxShape(2, 4, 6), 2);
        Check(new CapsuleShape(0.5f, 2), 1.5f);
        Check(new CylinderShape(1, 3), 1.5f);

        static void Check(CollisionShape shape, float height)
        {
            using var world = CreateWorld();
            var center = new Vector3(3, -2, 8);
            var target = world.CreateDynamicBody(1, shape, center);
            var origin = center + 5 * Vector3.UnitY;
            Assert.IsTrue(world.Raycast(origin, -7 * Vector3.UnitY, 10, out var hit), shape.GetType().Name);
            Assert.AreSame(target, hit.Body);
            Assert.AreEqual(5 - height, hit.Distance, 1e-5f);
            Assert.AreEqual(0f, Vector3.Distance(center + height * Vector3.UnitY, hit.Position), 1e-5f);
            Assert.AreEqual(0f, Vector3.Distance(Vector3.UnitY, hit.Normal), 1e-5f);
        }
    }

    [TestMethod]
    public void ClosestAndSortedHitsAgreeAndCanIgnoreOneBody()
    {
        using var world = CreateWorld();
        var far = world.CreateKinematicBody(10 * Vector3.UnitX, Sphere);
        var near = world.CreateDynamicBody(1, Sphere, 3 * Vector3.UnitX);
        var middle = world.CreateKinematicBody(6 * Vector3.UnitX, new BoxShape(2, 2, 2));
        var hits = world.RaycastAll(Vector3.Zero, Vector3.UnitX, 12);
        CollectionAssert.AreEqual(new[] { near, middle, far }, hits.Select(h => h.Body).ToArray());
        CollectionAssert.AreEqual(new[] { 2f, 5f, 9f }, hits.Select(h => h.Distance).ToArray());
        Assert.IsTrue(world.Raycast(Vector3.Zero, Vector3.UnitX, 12, out var first));
        Assert.AreEqual(hits[0], first);
        Assert.IsTrue(world.Raycast(Vector3.Zero, Vector3.UnitX, 12, out var next, ignore: near));
        Assert.AreEqual(hits[1], next);
        Assert.AreEqual(next, world.RaycastAll(Vector3.Zero, Vector3.UnitX, 7, ignore: near).Single());
        Assert.HasCount(3, hits);
    }

    [TestMethod]
    public void EqualDistanceHitsAgreeAcrossQueriesAndRespectTheIgnoredBody()
    {
        using var world = CreateWorld();
        var first = world.CreateKinematicBody(Vector3.Zero, Sphere);
        var second = world.CreateKinematicBody(Vector3.Zero, Sphere);
        foreach (var origin in new[] { -3 * Vector3.UnitX, Vector3.Zero })
        {
            var hits = world.RaycastAll(origin, Vector3.UnitX, 5);
            Assert.HasCount(2, hits);
            Assert.AreEqual(hits[0].Distance, hits[1].Distance);
            Assert.AreSame(first, hits[0].Body);
            Assert.AreSame(second, hits[1].Body);
            Assert.IsTrue(world.Raycast(origin, Vector3.UnitX, 5, out var nearest));
            Assert.AreEqual(hits[0], nearest);
            Assert.IsTrue(world.Raycast(origin, Vector3.UnitX, 5, out var remaining, ignore: first));
            Assert.AreEqual(hits[1], remaining);
        }
    }

    [TestMethod]
    public void RangeIncludesTheEndpointAndExcludesBodiesBehindTheOrigin()
    {
        using var world = CreateWorld();
        Assert.IsFalse(world.Raycast(Vector3.Zero, Vector3.UnitZ, 5, out var miss));
        Assert.AreEqual(default, miss);
        world.CreateKinematicBody(-2 * Vector3.UnitZ, Sphere);
        world.CreateDynamicBody(1, 1, Vector3.UnitZ);
        var target = world.CreateDynamicBody(1, Sphere, 6 * Vector3.UnitZ);
        Assert.IsEmpty(world.RaycastAll(Vector3.Zero, Vector3.UnitZ, 4.99f));
        Assert.IsFalse(world.Raycast(Vector3.Zero, Vector3.UnitZ, 4.99f, out _));
        Assert.IsTrue(world.Raycast(Vector3.Zero, Vector3.UnitZ, 5, out var hit));
        Assert.AreSame(target, hit.Body);
        Assert.AreEqual(hit, world.RaycastAll(Vector3.Zero, Vector3.UnitZ, 5).Single());
    }

    [TestMethod]
    public void RayStartingInsideReportsTheOriginWithoutASurfaceNormal()
    {
        using var world = CreateWorld();
        CollisionShape[] shapes = [Sphere, new BoxShape(2, 2, 2), new CapsuleShape(1, 2), new CylinderShape(1, 2)];
        foreach (var shape in shapes)
        {
            var body = world.CreateKinematicBody(Vector3.Zero, shape);
            var origin = new Vector3(0.1f, 0.2f, 0.3f);
            Assert.IsTrue(world.Raycast(origin, Vector3.UnitX, 2, out var hit), shape.GetType().Name);
            Assert.AreEqual(new RaycastHit(body, 0, origin, Vector3.Zero), hit);
            Assert.IsTrue(world.RemoveBody(body));
        }
    }

    [TestMethod]
    public void PoseChangesAreVisibleImmediatelyAndNormalsRotateWithTheShape()
    {
        using var world = CreateWorld();
        var box = world.CreateKinematicBody(20 * Vector3.UnitZ, new BoxShape(2, 6, 2));
        Assert.IsFalse(world.Raycast(Vector3.Zero, Vector3.UnitX, 10, out _));
        box.Position = 5 * Vector3.UnitX;
        Assert.IsTrue(world.Raycast(Vector3.Zero, Vector3.UnitX, 10, out var initial));
        Assert.AreEqual(4f, initial.Distance, 1e-5f);
        box.Orientation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 4);
        Assert.IsTrue(world.Raycast(Vector3.Zero, Vector3.UnitX, 10, out var rotated));
        Assert.AreEqual(5 - MathF.Sqrt(2), rotated.Distance, 1e-5f);
        var expectedNormal = Vector3.Normalize(new Vector3(-1, -1, 0));
        Assert.AreEqual(0f, Vector3.Distance(expectedNormal, rotated.Normal), 1e-5f);
        Assert.AreEqual(0L, world.StepCount);
    }

    [TestMethod]
    public void OldAndForeignReferencesCannotHideAReplacement()
    {
        using var world = CreateWorld();
        using var other = CreateWorld();
        var position = 3 * Vector3.UnitX;
        var foreign = other.CreateKinematicBody(position, Sphere);
        var original = world.CreateKinematicBody(position, Sphere);
        var saved = world.RaycastAll(Vector3.Zero, Vector3.UnitX, 5);
        Assert.IsTrue(world.RemoveBody(original));
        Assert.IsEmpty(world.RaycastAll(Vector3.Zero, Vector3.UnitX, 5));
        var replacement = world.CreateKinematicBody(position, Sphere);
        Assert.IsTrue(world.Raycast(Vector3.Zero, Vector3.UnitX, 5, out var hit, original));
        Assert.AreSame(replacement, hit.Body);
        Assert.AreSame(replacement, world.RaycastAll(Vector3.Zero, Vector3.UnitX, 5, foreign).Single().Body);
        Assert.AreSame(original, saved.Single().Body);
        Assert.IsFalse(saved.Single().Body.IsAlive);
    }

    [TestMethod]
    public void SleepingBodiesRemainQueryableWithoutChangingContactsOrTime()
    {
        using var world = CreateWorld();
        var anchor = world.CreateKinematicBody(Vector3.Zero, Sphere);
        var ball = world.CreateDynamicBody(1, Sphere, 2 * Vector3.UnitX);
        for (int i = 0; i < 200; i++)
            world.Step();
        var before = world.ContactEvents.Single();
        var hits = world.RaycastAll(-3 * Vector3.UnitX, Vector3.UnitX, 8);
        Assert.HasCount(2, hits);
        Assert.AreSame(anchor, hits[0].Body);
        Assert.AreSame(ball, hits[1].Body);
        Assert.AreEqual(200L, world.StepCount);
        Assert.AreEqual(before, world.ContactEvents.Single());
        Assert.AreEqual(before.Contact, world.Contacts.Single());
        Assert.AreEqual(Vector3.Zero, ball.LinearVelocity);
    }

    [TestMethod]
    public void DirectionMagnitudeDoesNotAffectDistance()
    {
        using var world = CreateWorld();
        var direction = new Vector3(3, 4, 0);
        world.CreateDynamicBody(1, Sphere, direction);
        foreach (float factor in new[] { 1e-30f, 1f, 1e30f })
        {
            Assert.IsTrue(world.Raycast(Vector3.Zero, direction * factor, 6, out var hit));
            Assert.AreEqual(4f, hit.Distance, 1e-5f);
            Assert.AreEqual(0f, Vector3.Distance(direction * 0.8f, hit.Position), 1e-5f);
        }
    }

    [TestMethod]
    public void InvalidRaysAndDisposedWorldAreRejected()
    {
        using var world = CreateWorld();
        foreach (float invalid in new[] { 0f, -1f, float.NaN, float.PositiveInfinity })
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => world.Raycast(Vector3.Zero, Vector3.UnitX, invalid, out _));
        var bad = new Vector3(1, float.NegativeInfinity, 0);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => world.RaycastAll(bad, Vector3.UnitX, 1));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => world.RaycastAll(Vector3.Zero, bad, 1));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => world.RaycastAll(Vector3.Zero, Vector3.Zero, 1));
        world.Dispose();
        Assert.ThrowsExactly<ObjectDisposedException>(() => world.Raycast(Vector3.Zero, Vector3.UnitX, 1, out _));
        Assert.ThrowsExactly<ObjectDisposedException>(() => world.RaycastAll(Vector3.Zero, Vector3.UnitX, 1));
    }
}
