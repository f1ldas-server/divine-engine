using System.Numerics;
using Divine.Engine.Astronomy;
using Divine.Engine.Desktop;
using Divine.Engine.Desktop.Rendering;
using Divine.Engine.Rendering;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenTK.Graphics.OpenGL4;

namespace Divine.Engine.Tests;

[TestClass]
public sealed class AstronomicalRendererTests
{
    [TestMethod, TestCategory("GPU"), DoNotParallelize]
    public void SurfaceDepthWinsAcrossScalesAndLocalDepthIsRestored()
    {
        var window = new WindowApplication("Astronomical depth", 320, 240) { DepthTestingEnabled = true };
        var eye = new WorldPosition(1e15, 0, -1e15);
        AstronomicalRenderer? renderer = null;
        bool rendered = false;
        window.GraphicsInitialized += () => renderer = new AstronomicalRenderer(window, """
            uniform vec3 tint;
            vec3 shadeSky(vec3 ray) { return vec3(0,0,1); }
            vec3 shadeSphere(vec3 ray, vec3 normal) { return tint; }
            """);
        window.Rendering += (width, height) =>
        {
            var pass = renderer!;
            var camera = new AstronomicalCamera(eye, new(0, 0, -1), new(0, 1, 0), 90, (double)width / height);
            void Body(double distance, double radius, Vector3 tint)
            {
                pass.Program.SetVector3("tint", tint);
                Assert.IsTrue(pass.DrawSphere(camera, eye + new Vector3d(0, 0, -distance), radius));
            }

            void Check(int x, int channel)
            {
                var pixel = new byte[4];
                GL.ReadPixels(width / 2 + x, height / 2, 1, 1, PixelFormat.Rgba, PixelType.UnsignedByte, pixel);
                Assert.AreEqual((byte)255, pixel[channel]);
                Assert.AreEqual((byte)0, pixel[(channel + 1) % 3]);
                Assert.AreEqual((byte)0, pixel[(channel + 2) % 3]);
            }

            pass.DrawSky(camera);
            Assert.IsFalse(pass.DrawSphere(camera, eye + new Vector3d(0, 0, 100), 1));
            Body(10, 1, Vector3.UnitX);
            Body(150_000_000_000, 30_000_000_000, Vector3.UnitY);
            Check(0, 0);
            Check(height / 12, 1);
            Check(height / 5, 2);
            pass.FinishBackground();

            var depth = new float[1];
            GL.ReadPixels(width / 2, height / 2, 1, 1, PixelFormat.DepthComponent, PixelType.Float, depth);
            Assert.AreEqual(1f, depth[0]);
            Body(150_000_000_000, 30_000_000_000, Vector3.UnitY);
            Body(10, 1, Vector3.UnitX);
            Check(0, 0);
            // Its center is farther, but the near surface is 8 m away, ahead of the red surface at 9 m.
            Body(12, 4, Vector3.UnitY);
            Check(0, 1);
            Assert.AreEqual(ErrorCode.NoError, GL.GetError());
            rendered = true;
            window.RequestStop();
        };
        window.GraphicsShutdown += () => renderer?.Dispose();
        GraphicsTestHost.Run(window);
        Assert.IsTrue(rendered);
        Assert.ThrowsExactly<ObjectDisposedException>(() => renderer!.FinishBackground());
    }
}
