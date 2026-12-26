using System.Numerics;
using Divine.Engine.Desktop;
using Divine.Engine.Rendering;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenTK.Graphics.OpenGL4;

namespace Divine.Engine.Tests;

[TestClass]
public sealed class CullingTests
{
    [TestMethod]
    public void BoundsMustBeFiniteAndOrdered()
    {
        Assert.ThrowsExactly<ArgumentException>(() => new BoundingBox(Vector3.UnitX, Vector3.Zero));
        Assert.ThrowsExactly<ArgumentException>(() => new BoundingBox(new(float.NaN), Vector3.One));
        Assert.ThrowsExactly<ArgumentException>(() => new BoundingBox(Vector3.Zero, new(float.PositiveInfinity)));
    }

    [TestMethod]
    public void AllSixPlanesKeepTouchingAndStraddlingBoxes()
    {
        var box = new BoundingBox(-Vector3.One, Vector3.One);
        foreach (var direction in new[] { Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ,
            -Vector3.UnitX, -Vector3.UnitY, -Vector3.UnitZ })
        {
            Assert.IsFalse(box.IntersectsFrustum(Matrix4x4.CreateTranslation(direction * 2.01f)));
            Assert.IsTrue(box.IntersectsFrustum(Matrix4x4.CreateTranslation(direction * 2)));
            Assert.IsTrue(box.IntersectsFrustum(Matrix4x4.CreateTranslation(direction * 1.99f)));
        }
        Assert.IsTrue(box.IntersectsFrustum(Matrix4x4.CreateScale(100)));
    }

    [TestMethod]
    public void PerspectiveHandlesNearFarBehindEyeAndAspectChanges()
    {
        var camera = new PerspectiveCamera(90, 1, 100);
        camera.LookAt(new(10, 0, 0), Vector3.Zero, Vector3.UnitY);
        var square = camera.GetViewProjection(1);
        var point = new BoundingBox(Vector3.Zero, Vector3.Zero);
        bool Visible(float x) => point.IntersectsFrustum(Matrix4x4.CreateTranslation(x, 0, 0) * square);
        Assert.IsFalse(Visible(11));
        Assert.IsFalse(Visible(9.1f));
        Assert.IsTrue(Visible(9));
        Assert.IsTrue(Visible(-90));
        Assert.IsFalse(Visible(-91));
        var side = Matrix4x4.CreateTranslation(0, 0, 15);
        Assert.IsFalse(point.IntersectsFrustum(side * square));
        Assert.IsTrue(point.IntersectsFrustum(side * camera.GetViewProjection(2)));
        var enclosing = new BoundingBox(new(-100), new(100));
        Assert.IsTrue(enclosing.IntersectsFrustum(square));
    }

    [TestMethod]
    public void MirroredShearedBoxUsesTheFurthestTransformedCorner()
    {
        var box = new BoundingBox(new(1, 0, 0), new(2, 1, 0));
        var model = Matrix4x4.CreateScale(-2, 0.5f, 1);
        model.M21 = -1;
        model *= Matrix4x4.CreateRotationZ(MathF.PI / 2);
        model.M42 = 6;
        Assert.IsTrue(box.IntersectsFrustum(model));
        model.M42 += 0.1f;
        Assert.IsFalse(box.IntersectsFrustum(model));
    }

    [TestMethod, TestCategory("GPU"), DoNotParallelize]
    public void IndexedBoundsSkipOffscreenSubmissionsAndDrawVisibleGeometry()
    {
        const string vertex = """
            #version 330 core
            layout(location = 0) in vec3 position;
            uniform mat4 transform;
            void main() { gl_Position = transform * vec4(position, 1.0); }
            """;
        const string fragment = """
            #version 330 core
            out vec4 color;
            void main() { color = vec4(1, 0, 0, 1); }
            """;
        var window = new WindowApplication("Culling check", 320, 240);
        bool rendered = false;
        window.Rendering += (width, height) =>
        {
            using var shader = window.CreateShaderProgram(vertex, fragment);
            using var mesh = window.CreateMesh([
                new(new Vector3(-1, -1, 0), Vector3.One), new(new Vector3(1, -1, 0), Vector3.One),
                new(new Vector3(0, 1, 0), Vector3.One), new(new Vector3(-100), Vector3.One)
            ], [0, 1, 2]);
            Assert.AreEqual(new Vector3(-1, -1, 0), mesh.Bounds.Min);
            Assert.AreEqual(new Vector3(1, 1, 0), mesh.Bounds.Max);
            GL.UseProgram(0);
            GL.BindVertexArray(0);
            Assert.IsFalse(mesh.DrawIfVisible(shader, "transform", Matrix4x4.CreateTranslation(4, 0, 0)));
            Assert.AreEqual(0, GL.GetInteger(GetPName.CurrentProgram));
            Assert.AreEqual(0, GL.GetInteger(GetPName.VertexArrayBinding));
            Assert.IsTrue(mesh.DrawIfVisible(shader, "transform", Matrix4x4.Identity));
            var pixel = new byte[4];
            GL.ReadPixels(width / 2, height / 2, 1, 1, PixelFormat.Rgba, PixelType.UnsignedByte, pixel);
            CollectionAssert.AreEqual(new byte[] { 255, 0, 0 }, pixel[..3]);
            Assert.AreEqual(ErrorCode.NoError, GL.GetError());
            rendered = true;
            window.RequestStop();
        };

        GraphicsTestHost.Run(window);
        Assert.IsTrue(rendered);
    }
}
