using System.Numerics;
using Divine.Engine.Desktop;
using Divine.Engine.Desktop.Rendering;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenTK.Graphics.OpenGL4;

namespace Divine.Engine.Tests;

[TestClass]
public sealed class ShadowMapTests
{
    [TestMethod]
    public void AllocationRequiresValidDimensionsAndAnActiveWindow()
    {
        var window = new WindowApplication("Test", 320, 240);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => window.CreateShadowMap(0));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => window.CreateShadowMap(128, -1));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => window.CreateShadowMap(128, Lighting.MaxPointLights + 1));
        Assert.ThrowsExactly<InvalidOperationException>(() => window.CreateShadowMap(128));
    }

    [TestMethod, TestCategory("GPU"), DoNotParallelize]
    public void ShadowsOccludeOnlyBlockedLightsAndRestoreRenderState()
    {
        const string vertex = """
            #version 330 core
            layout(location = 0) in vec3 position;
            void main() { gl_Position = vec4(position, 1.0); }
            """;
        string fragment = "#version 330 core\n" + ShadowMap.FragmentSource + "\n" + Lighting.FragmentSource + "\n" + """
            uniform mat4 orientation;
            out vec4 color;
            void main()
            {
                vec3 normal = mat3(orientation) * vec3(0, 0, 1);
                color = vec4(divineLight(vec3(0), normal), 1.0);
            }
            """;
        var window = new WindowApplication("Shadow check", 320, 240);
        bool rendered = false;
        window.Rendering += (width, height) =>
        {
            using var shader = window.CreateShaderProgram(vertex, fragment);
            using var quad = window.CreateMesh([
                new(new Vector3(-1, -1, 0), Vector3.One), new(new Vector3(1, -1, 0), Vector3.One),
                new(new Vector3(1, 1, 0), Vector3.One), new(new Vector3(-1, 1, 0), Vector3.One)
            ], [0, 1, 2, 0, 2, 3]);
            using var map = window.CreateShadowMap(128, 1);
            Vector3 ambient = new(0, 0, 0.2f);
            var sun = new DirectionalLight(-Vector3.UnitZ, Vector3.UnitX, 0.5f);
            var point = new PointLight(2 * Vector3.UnitZ, Vector3.UnitY, 4, 4);
            var center = Vector3.Zero;
            Assert.ThrowsExactly<InvalidOperationException>(() => shader.SetShadowedLights(ambient, map));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => map.Render([], center, 0));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => map.Render([], center, 4, sun, [point, point]));
            Assert.ThrowsExactly<ArgumentException>(() => map.Render([], center, 4, sun, [default]));

            void Check(byte red, byte green)
            {
                quad.Draw();
                var pixel = new byte[4];
                GL.ReadPixels(width / 2, height / 2, 1, 1, PixelFormat.Rgba, PixelType.UnsignedByte, pixel);
                byte[] expected = [red, green, 51];
                for (int i = 0; i < 3; i++)
                    Assert.IsLessThanOrEqualTo(1, Math.Abs(pixel[i] - expected[i]), $"Channel {i} was {pixel[i]}");
            }

            shader.SetMatrix4("orientation", Matrix4x4.Identity);
            shader.SetLights(ambient, sun, [point]);
            Check(128, 115);
            int program = GL.GetInteger(GetPName.CurrentProgram);
            int array = GL.GetInteger(GetPName.VertexArrayBinding);
            var blocker = new ShadowCaster(quad, Matrix4x4.CreateTranslation(0, 0, 1));
            map.Render([blocker], center, 4, sun, [point]);
            Assert.AreEqual(program, GL.GetInteger(GetPName.CurrentProgram));
            Assert.AreEqual(array, GL.GetInteger(GetPName.VertexArrayBinding));
            Assert.AreEqual(0, GL.GetInteger(GetPName.DrawFramebufferBinding));
            Assert.IsFalse(GL.IsEnabled(EnableCap.DepthTest));
            var viewport = new int[4];
            GL.GetInteger(GetPName.Viewport, viewport);
            CollectionAssert.AreEqual(new[] { 0, 0, width, height }, viewport);
            shader.SetShadowedLights(ambient, map);
            Check(0, 0);

            // A blocker beyond the lamp still intercepts parallel sunlight.
            var offscreen = Matrix4x4.CreateScale(0.5f) * Matrix4x4.CreateTranslation(0, 0, 3);
            Assert.IsFalse(quad.Bounds.IntersectsFrustum(offscreen));
            map.Render([new(quad, offscreen), new(quad, Matrix4x4.CreateTranslation(80, 0, 3))],
                center, 4, sun, [point]);
            // One sun draw and only the positive Z face of the lamp. The distant quad misses both.
            Assert.AreEqual(2, map.LastDrawCount);
            shader.SetShadowedLights(ambient, map);
            Check(0, 115);
            map.Render([], center, 4, sun, [point]);
            Assert.AreEqual(0, map.LastDrawCount);
            shader.SetShadowedLights(ambient, map);
            Check(128, 115);

            foreach (var rotation in new[] { Matrix4x4.Identity, Matrix4x4.CreateRotationX(MathF.PI),
                Matrix4x4.CreateRotationX(MathF.PI / 2), Matrix4x4.CreateRotationX(-MathF.PI / 2),
                Matrix4x4.CreateRotationY(MathF.PI / 2), Matrix4x4.CreateRotationY(-MathF.PI / 2) })
            {
                var lamp = new PointLight(Vector3.Transform(point.Position, rotation), Vector3.UnitY, 4, 4);
                shader.SetMatrix4("orientation", rotation);
                map.Render([new(quad, blocker.Model * rotation)], center, 4, points: [lamp]);
                shader.SetShadowedLights(ambient, map);
                Check(0, 0);
                shader.SetLights(ambient, points: [lamp]);
                Check(0, 115);
            }

            GL.ActiveTexture(TextureUnit.Texture1);
            int texture = GL.GetInteger(GetPName.TextureBinding2DArray);
            GL.ActiveTexture(TextureUnit.Texture0);
            Assert.IsTrue(GL.IsTexture(texture));
            map.Dispose();
            Assert.IsFalse(GL.IsTexture(texture));
            Assert.ThrowsExactly<ObjectDisposedException>(() => shader.SetShadowedLights(ambient, map));
            Assert.ThrowsExactly<ObjectDisposedException>(() => map.Render([], center, 4));
            Assert.AreEqual(ErrorCode.NoError, GL.GetError());
            rendered = true;
            window.RequestStop();
        };

        GraphicsTestHost.Run(window);
        Assert.IsTrue(rendered);
    }
}
