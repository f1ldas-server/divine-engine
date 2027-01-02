using Divine.Engine.Astronomy;
using Divine.Engine.Rendering;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Divine.Engine.Tests;

[TestClass]
public sealed class AstronomicalCameraTests
{
    private static readonly Vector3d Forward = new(0, 0, -1), Up = new(0, 1, 0);
    private static AstronomicalCamera Camera(WorldPosition eye = default) => new(eye, Forward, Up, 90, 2);

    [TestMethod]
    public void AngularSizeAndBoundsAreIndependentOfAbsoluteScale()
    {
        var camera = Camera();
        Assert.IsTrue(camera.TryProject(new WorldPosition(0, 0, -10), 5, out var close));
        Assert.IsTrue(camera.TryProject(new WorldPosition(0, 0, -1e45), 5e44, out var far));
        Assert.AreEqual(Math.PI / 6, close.AngularRadius, 1e-14);
        Assert.AreEqual(5.0, close.SurfaceDistance);
        Assert.AreEqual(close.AngularRadius, far.AngularRadius, 1e-14);
        Assert.AreEqual(close.Min, far.Min);
        Assert.AreEqual(close.Max, far.Max);
        Assert.AreEqual(-close.Min, close.Max);
        Assert.AreEqual(close.Max.Y / 2, close.Max.X, 1e-6f);
    }

    [TestMethod]
    public void MovingTheSceneAndChangingTheLocalOriginPreserveTheProjection()
    {
        var offset = new Vector3d(0.125, -0.5, -20);
        var eye = new WorldPosition(1e15, -1e15, 1e15);
        var origin = new FloatingOrigin(64, eye);
        var body = eye + offset;
        Assert.IsTrue(Camera().TryProject(default(WorldPosition) + offset, 1, out var expected));
        Assert.IsTrue(Camera(eye).TryProject(body, 1, out var actual));
        Assert.AreEqual(expected, actual);
        origin.Follow(eye + new Vector3d(128, 0, 0));
        Assert.IsTrue(Camera(origin.ToWorld(origin.ToLocal(eye))).TryProject(body, 1, out var shifted));
        Assert.AreEqual(expected, shifted);
    }

    [TestMethod]
    public void SidePlanesClipTheBoundsWithoutDroppingVisibleLimbs()
    {
        var camera = Camera();
        Assert.IsFalse(camera.TryProject(new(0, 0, 5), 1, out _));
        Assert.IsFalse(camera.TryProject(new(24, 0, -10), 1, out _));
        Assert.IsFalse(camera.TryProject(new(0, -13, -10), 1, out _));
        Assert.IsTrue(camera.TryProject(new(20.5, 0, -10), 1, out var limb));
        Assert.AreEqual(1f, limb.Max.X);
        Assert.IsGreaterThan(0f, limb.Min.X);
        Assert.IsTrue(camera.TryProject(new(-1.1, 0, -0.5), 1, out var grazing));
        Assert.AreEqual(-1f, grazing.Min.X);
        Assert.IsFalse(camera.TryProject(new(0, 0, -1), 1, out _));
        Assert.IsFalse(camera.TryProject(default, 1, out _));
    }

    [TestMethod]
    public void ObliqueCameraBuildsAnOrthonormalBasis()
    {
        var camera = new AstronomicalCamera(default, new(5, 4, -2), new(1, 8, 1), 43, 0.6);
        Assert.AreEqual(0.0, Vector3d.Dot(camera.Up, camera.Forward), 1e-14);
        Assert.AreEqual(0.0, Vector3d.Dot(camera.Right, camera.Up), 1e-14);
        Assert.AreEqual(1.0, camera.Right.Length(), 1e-14);
        Assert.AreEqual(1.0, camera.Up.Length(), 1e-14);
        var center = camera.Position + camera.Forward * 1000 + camera.Right * 100;
        Assert.IsTrue(camera.TryProject(center, 10, out var sphere));
        Assert.IsGreaterThan(0f, sphere.Min.X);
    }

    [TestMethod]
    public void RejectsDegenerateViewsAndInvalidRadii()
    {
        Assert.ThrowsExactly<ArgumentException>(() => new AstronomicalCamera(default, default, Up, 60, 1));
        Assert.ThrowsExactly<ArgumentException>(() => new AstronomicalCamera(default, Up, -Up, 60, 1));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new AstronomicalCamera(default, Forward, Up, 180, 1));
        foreach (double value in new[] { -1, 0, double.NaN, double.PositiveInfinity })
        {
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new AstronomicalCamera(default, Forward, Up, value, 1));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new AstronomicalCamera(default, Forward, Up, 60, value));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Camera().TryProject(default, value, out _));
        }
    }
}
