using System.Numerics;
using Divine.Engine.Physics;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Divine.Engine.Tests;

[TestClass]
public sealed class CollisionShapeTests
{
    private static PhysicsWorld CreateWorld() => new(TimeSpan.FromMilliseconds(10));

    [TestMethod]
    public void DynamicShapesMeetABoxAtTheirExpectedHeight()
    {
        CheckHeight(new SphereShape(0.5f), 0.5f);
        CheckHeight(new BoxShape(1, 1.5f, 2), 0.75f);
        CheckHeight(new CapsuleShape(0.25f, 1.5f), 1f);
        CheckHeight(new CylinderShape(0.5f, 2.5f), 1.25f);

        static void CheckHeight(CollisionShape shape, float expected)
        {
            using var world = CreateWorld();
            var floor = world.CreateKinematicBody(new Vector3(0, -0.5f, 0), new BoxShape(8, 1, 8));
            var body = world.CreateDynamicBody(1, shape, new Vector3(0, 3, 0));
            body.LinearVelocity = -2 * Vector3.UnitY;
            float closest = ClosestDistance(world, body, Vector3.UnitY, 175);
            Assert.AreSame(shape, body.Shape);
            Assert.AreEqual(expected, closest, 0.01f, shape.GetType().Name);
            Assert.AreEqual(-0.5f, floor.Position.Y);
            Assert.IsNull(floor.PrincipalMomentsOfInertia);
        }
    }

    [TestMethod]
    public void BoxInertiaAndAngularResponseFollowTheLocalAxes()
    {
        using var world = CreateWorld();
        var box = world.CreateDynamicBody(12, new BoxShape(2, 4, 6));
        Assert.IsNull(box.MomentOfInertia);
        var moments = box.PrincipalMomentsOfInertia!.Value;
        Assert.AreEqual(52f, moments.X, 1e-4f);
        Assert.AreEqual(40f, moments.Y, 1e-4f);
        Assert.AreEqual(20f, moments.Z, 1e-4f);
        box.Orientation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2);
        box.ApplyAngularImpulse(40 * Vector3.UnitX);
        Assert.AreEqual(1f, box.AngularVelocity.X, 1e-5f);
    }

    [TestMethod]
    public void SphereInertiaScalesWithMassAndRadiusSquared()
    {
        using var world = CreateWorld();
        var sphere = world.CreateDynamicBody(5, new SphereShape(2));
        Assert.AreEqual(8f, sphere.MomentOfInertia!.Value, 1e-5f);
        sphere.ApplyAngularImpulse(8 * Vector3.UnitY);
        Assert.AreEqual(1f, sphere.AngularVelocity.Y, 1e-5f);
    }

    [TestMethod]
    public void MovingAndRotatingAKinematicBoxChangesTheCollisionSurface()
    {
        using var world = CreateWorld();
        var wall = world.CreateKinematicBody(100 * Vector3.UnitY, new BoxShape(1, 4, 2));
        world.Step();
        wall.Position = Vector3.Zero;
        wall.Orientation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2);
        var ball = LaunchBall(world);
        Assert.AreEqual(2.5f, ClosestDistance(world, ball, -Vector3.UnitX, 150), 0.01f);
        Assert.AreEqual(Vector3.Zero, wall.Position);
    }

    [TestMethod]
    public void ReusingGeometrySurvivesRemovalAndWorldDisposal()
    {
        var shape = new SphereShape(0.5f);
        using var world = CreateWorld();
        var removed = world.CreateKinematicBody(-2 * Vector3.UnitX, shape);
        var survivor = world.CreateKinematicBody(Vector3.Zero, shape);
        Assert.IsTrue(world.RemoveBody(removed));
        world.CreateKinematicBody(10 * Vector3.UnitX, new SphereShape(2));
        using (var other = CreateWorld())
            other.CreateDynamicBody(2, shape);

        var ball = LaunchBall(world);
        Assert.AreEqual(1f, ClosestDistance(world, ball, -Vector3.UnitX, 150), 0.01f);
        Assert.IsTrue(world.RemoveBody(survivor));
        float start = ball.Position.X;
        ball.LinearVelocity = 2 * Vector3.UnitX;
        Advance(world, 100);
        Assert.AreEqual(start + 2, ball.Position.X, 1e-5f);
    }

    [TestMethod]
    public void ShapelessBodiesStillPassThroughGeometry()
    {
        using var world = CreateWorld();
        world.CreateKinematicBody(Vector3.Zero, new BoxShape(1, 2, 3));
        var body = world.CreateDynamicBody(1, 1, -Vector3.UnitX);
        Assert.IsNull(body.Shape);
        body.LinearVelocity = 2 * Vector3.UnitX;
        Advance(world, 100);
        Assert.AreEqual(1f, body.Position.X, 1e-5f);
    }

    [TestMethod]
    public void ShapeDimensionsMustBePositiveAndUsableInSinglePrecision()
    {
        foreach (float invalid in new[] { -1f, 0f, float.NaN, float.PositiveInfinity, float.Epsilon, float.MaxValue })
        {
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new SphereShape(invalid));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new BoxShape(invalid, 1, 1));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new BoxShape(1, invalid, 1));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new BoxShape(1, 1, invalid));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new CapsuleShape(invalid, 1));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new CapsuleShape(1, invalid));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new CylinderShape(invalid, 1));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new CylinderShape(1, invalid));
        }
    }

    [TestMethod]
    public void FailedCreationLeavesNoBodiesAndDisposedWorldRejectsNewOnes()
    {
        using var world = CreateWorld();
        var shape = new SphereShape(2);
        Assert.ThrowsExactly<ArgumentNullException>(() => world.CreateDynamicBody(1, null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => world.CreateKinematicBody(Vector3.Zero, null!));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => world.CreateDynamicBody(-1, shape));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => world.CreateDynamicBody(float.MaxValue, shape));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() =>
            world.CreateKinematicBody(new Vector3(float.NaN), shape));
        Assert.AreEqual(0, world.BodyCount);
        world.Dispose();
        Assert.ThrowsExactly<ObjectDisposedException>(() => world.CreateDynamicBody(1, shape));
        Assert.ThrowsExactly<ObjectDisposedException>(() => world.CreateKinematicBody(Vector3.Zero, shape));
    }

    private static RigidBody LaunchBall(PhysicsWorld world)
    {
        var ball = world.CreateDynamicBody(1, new SphereShape(0.5f), -3 * Vector3.UnitX);
        ball.LinearVelocity = 2 * Vector3.UnitX;
        return ball;
    }

    // Measure the surface at impact, before any rebound carries the body away.
    private static float ClosestDistance(PhysicsWorld world, RigidBody body, Vector3 normal, int steps)
    {
        float minimum = float.PositiveInfinity;
        for (int i = 0; i < steps; i++)
        {
            world.Step();
            minimum = MathF.Min(minimum, Vector3.Dot(body.Position, normal));
        }
        return minimum;
    }

    private static void Advance(PhysicsWorld world, int steps)
    {
        for (int i = 0; i < steps; i++)
            world.Step();
    }
}
