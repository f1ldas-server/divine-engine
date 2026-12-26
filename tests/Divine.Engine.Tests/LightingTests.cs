using System.Numerics;
using Divine.Engine.Desktop;
using Divine.Engine.Desktop.Rendering;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenTK.Graphics.OpenGL4;

namespace Divine.Engine.Tests;

[TestClass]
public sealed class LightingTests
{
    [TestMethod]
    public void LightsNormalizeRayDirectionAndScaleColor()
    {
        var sun = new DirectionalLight(new Vector3(0, -4, 0), Vector3.One, 0.25f);
        Assert.AreEqual(-Vector3.UnitY, sun.Direction);
        Assert.AreEqual(new Vector3(0.25f), sun.Radiance);
        var point = new PointLight(Vector3.UnitX, new Vector3(1, 0.5f, 0), 8, 3);
        Assert.AreEqual(Vector3.UnitX, point.Position);
        Assert.AreEqual(new Vector3(3, 1.5f, 0), point.Radiance);
        Assert.AreEqual(8f, point.Range);
    }

    [TestMethod]
    public void InvalidLightingParametersAreRejected()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new DirectionalLight(Vector3.Zero, Vector3.One));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new PointLight(Vector3.Zero, Vector3.One, 0));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() =>
            new PointLight(new Vector3(float.NaN), Vector3.One, 1));
        foreach (float invalid in new[] { -1f, float.NaN, float.PositiveInfinity })
        {
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new DirectionalLight(Vector3.UnitX, new(invalid)));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new PointLight(Vector3.Zero, Vector3.One, invalid));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new PointLight(Vector3.Zero, Vector3.One, 1, invalid));
        }
    }

    [TestMethod]
    public void LegacyVerticesHaveZeroNormalsAndNonFiniteNormalsFailBeforeUpload()
    {
        var old = new MeshVertex(Vector3.Zero, Vector3.One, Vector2.One);
        Assert.AreEqual(Vector3.Zero, old.Normal);
        var bad = new MeshVertex(Vector3.Zero, Vector3.One, Vector2.Zero, new Vector3(0, 0, float.NaN));
        var window = new WindowApplication("Test", 320, 240);
        Assert.ThrowsExactly<ArgumentException>(() => window.CreateMesh([old, old, bad], [0, 1, 2]));
    }

    [TestMethod, TestCategory("GPU"), DoNotParallelize]
    public void DiffuseLightingHandlesRangeDirectionAndRemovingLights()
    {
        const string vertex = """
            #version 330 core
            layout(location = 0) in vec3 position;
            layout(location = 3) in vec3 normal;
            out vec3 n;
            void main() { gl_Position = vec4(position, 1.0); n = normal; }
            """;
        string fragment = "#version 330 core\n" + Lighting.FragmentSource + "\n" + """
            in vec3 n;
            out vec4 color;
            void main() { color = vec4(divineLight(vec3(0), n), 1.0); }
            """;

        var window = new WindowApplication("Lighting check", 320, 240);
        bool rendered = false;
        window.Rendering += (width, height) =>
        {
            using var shader = window.CreateShaderProgram(vertex, fragment);
            using var incompatible = window.CreateShaderProgram(vertex, """
                #version 330 core
                out vec4 color;
                void main() { color = vec4(1); }
                """);
            static MeshVertex Vertex(float x, float y) =>
                new(new Vector3(x, y, 0), Vector3.One, Vector2.Zero, 2 * Vector3.UnitZ);
            using var triangle = window.CreateMesh([Vertex(-1, -1), Vertex(1, -1), Vertex(0, 1)], [0, 1, 2]);

            void Check(byte r, byte g, byte b)
            {
                triangle.Draw();
                var pixel = new byte[4];
                GL.ReadPixels(width / 2, height / 2, 1, 1, PixelFormat.Rgba, PixelType.UnsignedByte, pixel);
                byte[] expected = [r, g, b];
                for (int i = 0; i < 3; i++)
                    Assert.IsLessThanOrEqualTo(1, Math.Abs(pixel[i] - expected[i]));
            }

            var sun = new DirectionalLight(-Vector3.UnitZ, Vector3.UnitX, 0.5f);
            var behind = new DirectionalLight(Vector3.UnitZ, Vector3.One);
            var blue = new PointLight(Vector3.UnitZ, Vector3.UnitZ, 2);
            shader.SetLights(Vector3.UnitY * 0.25f, sun, [blue]);
            // At distance one and range two, attenuation is (1 - 1/4)^2 / 2.
            Check(128, 64, 72);
            shader.SetLights(Vector3.Zero, behind, [blue, blue, blue, new(Vector3.UnitZ, Vector3.UnitX, 2)]);
            Check(72, 0, 215);
            shader.SetLights(Vector3.Zero, points: [new(Vector3.UnitZ, Vector3.One, 1),
                new(-Vector3.UnitZ, Vector3.One, 2), new(Vector3.Zero, Vector3.One, 2)]);
            Check(0, 0, 0);
            shader.SetLights(Vector3.Zero, points: [blue]);
            Check(0, 0, 72);
            shader.SetLights(Vector3.UnitX);
            Check(255, 0, 0);

            int current = GL.GetInteger(GetPName.CurrentProgram);
            Assert.ThrowsExactly<InvalidOperationException>(() => incompatible.SetLights(Vector3.One));
            Assert.AreEqual(current, GL.GetInteger(GetPName.CurrentProgram));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => shader.SetLights(new(float.NaN)));
            Assert.ThrowsExactly<ArgumentException>(() => shader.SetLights(Vector3.One, points: [default]));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() =>
                shader.SetLights(Vector3.One, points: new PointLight[Lighting.MaxPointLights + 1]));
            Assert.AreEqual(ErrorCode.NoError, GL.GetError());
            shader.Dispose();
            Assert.ThrowsExactly<ObjectDisposedException>(() => shader.SetLights(Vector3.One));
            rendered = true;
            window.RequestStop();
        };

        GraphicsTestHost.Run(window);
        Assert.IsTrue(rendered);
    }
}
