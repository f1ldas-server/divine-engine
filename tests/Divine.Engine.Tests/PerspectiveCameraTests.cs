using System.Numerics;
using Divine.Engine.Desktop;
using Divine.Engine.Desktop.Rendering;
using Divine.Engine.Rendering;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenTK.Graphics.OpenGL4;

namespace Divine.Engine.Tests;

[TestClass]
public sealed class PerspectiveCameraTests
{
    private static Vector3 Project(PerspectiveCamera camera, Vector3 point, float aspect = 1)
    {
        Vector4 clip = Vector4.Transform(new Vector4(point, 1), camera.GetViewProjection(aspect));
        return new Vector3(clip.X, clip.Y, clip.Z) / clip.W;
    }

    [TestMethod]
    public void ProjectionMapsOpenGLClippingPlanesAndRejectsPointsBehindCamera()
    {
        var camera = new PerspectiveCamera(90, 1, 10);
        Assert.AreEqual(-1f, Project(camera, -Vector3.UnitZ).Z, 1e-5f);
        Assert.AreEqual(1f, Project(camera, -10 * Vector3.UnitZ).Z, 1e-5f);
        Assert.IsLessThan(-1f, Project(camera, -0.5f * Vector3.UnitZ).Z);
        Assert.IsGreaterThan(1f, Project(camera, -11 * Vector3.UnitZ).Z);
        Vector4 behind = Vector4.Transform(new Vector4(0, 0, 1, 1), camera.GetViewProjection(1));
        Assert.IsLessThan(0f, behind.W);
    }

    [TestMethod]
    public void FramebufferAspectChangesHorizontalScaleAndDistanceChangesApparentSize()
    {
        var camera = new PerspectiveCamera(90);
        var point = new Vector3(1, 1, -2);
        Assert.AreEqual(0.25f, Project(camera, point, 2).X, 1e-5f);
        Assert.AreEqual(1f, Project(camera, point, 0.5f).X, 1e-5f);
        Assert.AreEqual(0.5f, Project(camera, point, 0.5f).Y, 1e-5f);
        Assert.AreEqual(0.25f, Project(camera, new Vector3(1, 1, -4)).Y, 1e-5f);
        var narrow = new PerspectiveCamera(45);
        Assert.IsGreaterThan(Project(camera, point).Y, Project(narrow, point).Y);
    }

    [TestMethod]
    public void LookAtCentersAnOffsetTargetWithTheExpectedHandedness()
    {
        var camera = new PerspectiveCamera(90);
        var target = new Vector3(2, 1, -7);
        var eye = target + 4 * Vector3.UnitX;
        camera.LookAt(eye, target, Vector3.UnitY);
        Assert.AreEqual(eye, camera.Position);
        Assert.AreEqual(0f, Project(camera, target).X, 1e-5f);
        Assert.AreEqual(0f, Project(camera, target).Y, 1e-5f);
        Assert.AreEqual(0.25f, Project(camera, target - Vector3.UnitZ).X, 1e-5f);
        Assert.AreEqual(0.25f, Project(camera, target + Vector3.UnitY).Y, 1e-5f);
    }

    [TestMethod]
    public void InvalidLensAndAspectAreRejected()
    {
        var camera = new PerspectiveCamera();
        foreach (float invalid in new[] { -1f, 0f, float.NaN, float.PositiveInfinity })
        {
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new PerspectiveCamera(invalid));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new PerspectiveCamera(60, invalid));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new PerspectiveCamera(60, 1, invalid));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => camera.GetProjection(invalid));
        }
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new PerspectiveCamera(180));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new PerspectiveCamera(60, 2, 2));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new PerspectiveCamera(60, 2, 1));
    }

    [TestMethod]
    public void InvalidViewLeavesPreviousPoseIntact()
    {
        var camera = new PerspectiveCamera();
        var eye = new Vector3(1, 2, 3);
        camera.LookAt(eye, Vector3.Zero, Vector3.UnitY);
        Matrix4x4 view = camera.View;
        Assert.ThrowsExactly<ArgumentException>(() => camera.LookAt(eye, eye, Vector3.UnitY));
        Assert.ThrowsExactly<ArgumentException>(() => camera.LookAt(Vector3.Zero, eye, Vector3.Zero));
        Assert.ThrowsExactly<ArgumentException>(() => camera.LookAt(Vector3.Zero, eye, -eye));
        Assert.ThrowsExactly<ArgumentException>(() => camera.LookAt(new(float.NaN), eye, Vector3.UnitY));
        Assert.ThrowsExactly<ArgumentException>(() => camera.LookAt(eye, new(float.PositiveInfinity), Vector3.UnitY));
        Assert.AreEqual(eye, camera.Position);
        Assert.AreEqual(view, camera.View);
    }

    [TestMethod, TestCategory("GPU"), DoNotParallelize]
    public void MatrixUploadAndDepthTestHideFarGeometryAndClearBetweenFrames()
    {
        var window = new WindowApplication("Camera check", 320, 240) { DepthTestingEnabled = true };
        var camera = new PerspectiveCamera();
        camera.LookAt(new Vector3(0, 0, 3), Vector3.Zero, Vector3.UnitY);
        ShaderProgram? program = null;
        Mesh? triangle = null;
        int frames = 0;
        window.GraphicsInitialized += () =>
        {
            program = window.CreateShaderProgram("""
                #version 330 core
                layout(location = 0) in vec3 position;
                uniform mat4 transform;
                void main() { gl_Position = transform * vec4(position, 1.0); }
                """, """
                #version 330 core
                uniform float red;
                out vec4 color;
                void main() { color = vec4(red, 0, 1.0 - red, 1); }
                """);
            triangle = window.CreateMesh([
                new(new Vector3(-1, -1, 0), Vector3.One),
                new(new Vector3(1, -1, 0), Vector3.One),
                new(new Vector3(0, 1, 0), Vector3.One)
            ], [0, 1, 2]);
            Assert.ThrowsExactly<ArgumentException>(() => program.SetMatrix4("red", Matrix4x4.Identity));
            Assert.ThrowsExactly<ArgumentException>(() => program.SetFloat("transform", 1));
        };
        window.Rendering += (width, height) =>
        {
            var vp = camera.GetViewProjection((float)width / height);
            void Draw(float z, float red)
            {
                program!.SetMatrix4("transform", Matrix4x4.CreateTranslation(0, 0, z) * vp);
                program.SetFloat("red", red);
                triangle!.Draw();
            }

            // Near blue wins on frame one. Frame two must have cleared that depth.
            // With testing disabled on frame three the last draw wins.
            if (frames != 1)
                Draw(1, 0);
            Draw(-1, 1);
            var pixel = new byte[4];
            GL.ReadPixels(width / 2, height / 2, 1, 1, PixelFormat.Rgba, PixelType.UnsignedByte, pixel);
            Assert.AreEqual(frames == 0 ? (byte)255 : (byte)0, pixel[2]);
            Assert.AreEqual(frames == 0 ? (byte)0 : (byte)255, pixel[0]);
            Assert.AreEqual(ErrorCode.NoError, GL.GetError());
            if (++frames == 2)
                window.DepthTestingEnabled = false;
            if (frames == 3)
                window.RequestStop();
        };
        window.GraphicsShutdown += () =>
        {
            triangle?.Dispose();
            program?.Dispose();
        };

        GraphicsTestHost.Run(window);
        Assert.AreEqual(3, frames);
        Assert.ThrowsExactly<ObjectDisposedException>(() => program!.SetMatrix4("transform", Matrix4x4.Identity));
    }
}
