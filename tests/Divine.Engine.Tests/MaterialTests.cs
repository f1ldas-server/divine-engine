using System.Numerics;
using Divine.Engine.Desktop;
using Divine.Engine.Desktop.Rendering;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenTK.Graphics.OpenGL4;

namespace Divine.Engine.Tests;

[TestClass]
public sealed class MaterialTests
{
    [TestMethod]
    public void SolidColorIsIndependentOfTheSourceAndNeedsNoGraphicsContext()
    {
        var rgba = new Vector4(0, 0.25f, 1, 0.5f);
        var material = new Material(rgba);
        rgba.W = 1;
        Assert.AreEqual(new Vector4(0, 0.25f, 1, 0.5f), material.BaseColor);
        Assert.IsNull(material.BaseTexture);
    }

    [TestMethod]
    public void ChannelsMustBeFiniteAndNormalized()
    {
        foreach (float invalid in new[] { -0.01f, 1.01f, float.NaN, float.NegativeInfinity, float.PositiveInfinity })
        {
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new Material(new(invalid, 0, 0, 1)));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new Material(new(0, invalid, 0, 1)));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new Material(new(0, 0, invalid, 1)));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new Material(new(0, 0, 0, invalid)));
        }
    }

    [TestMethod, TestCategory("GPU"), DoNotParallelize]
    public void MaterialsRebindSharedTexturesAndRejectIncompatiblePrograms()
    {
        const string vertex = """
            #version 330 core
            layout(location = 0) in vec3 position;
            void main() { gl_Position = vec4(position, 1.0); }
            """;
        const string fragment = """
            #version 330 core
            uniform vec4 baseColor;
            uniform sampler2D baseTexture;
            uniform float useBaseTexture;
            out vec4 color;
            void main()
            {
                color = baseColor;
                if (useBaseTexture > 0.5)
                    color *= texture(baseTexture, vec2(0.5));
            }
            """;
        var window = new WindowApplication("Material check", 320, 240);
        bool rendered = false;
        window.Rendering += (width, height) =>
        {
            using var mesh = window.CreateMesh([
                new(new Vector3(-1, -1, 0), Vector3.One),
                new(new Vector3(1, -1, 0), Vector3.One),
                new(new Vector3(0, 1, 0), Vector3.One)
            ], [0, 1, 2]);
            using var first = window.CreateShaderProgram(vertex, fragment);
            using var second = window.CreateShaderProgram(vertex, fragment);
            using var solidOnly = window.CreateShaderProgram(vertex, """
                #version 330 core
                uniform vec4 baseColor;
                out vec4 color;
                void main() { color = baseColor; }
                """);
            using var incomplete = window.CreateShaderProgram(vertex, """
                #version 330 core
                uniform vec4 baseColor;
                uniform float useBaseTexture;
                out vec4 color;
                void main() { color = baseColor * useBaseTexture; }
                """);
            using var warm = window.CreateTexture2D(1, 1, [240, 80, 20, 255]);
            using var cool = window.CreateTexture2D(1, 1, [10, 64, 250, 255]);
            var orange = new Material(new Vector4(0.5f, 1, 1, 1), warm);
            var blue = new Material(Vector4.One, cool);
            var green = new Material(new Vector4(0, 1, 0, 1));

            void Check(ShaderProgram program, Material material, byte r, byte g, byte b)
            {
                program.SetMaterial(material);
                mesh.Draw();
                var pixel = new byte[4];
                GL.ReadPixels(width / 2, height / 2, 1, 1, PixelFormat.Rgba, PixelType.UnsignedByte, pixel);
                CollectionAssert.AreEqual(new byte[] { r, g, b }, pixel[..3]);
            }

            Check(first, orange, 120, 80, 20);
            Check(first, green, 0, 255, 0);
            Check(second, blue, 10, 64, 250);
            Check(first, orange, 120, 80, 20);
            Check(second, orange, 120, 80, 20);
            Check(solidOnly, green, 0, 255, 0);
            int previous = GL.GetInteger(GetPName.CurrentProgram);
            Assert.ThrowsExactly<ArgumentNullException>(() => first.SetMaterial(null!));
            Assert.ThrowsExactly<InvalidOperationException>(() => incomplete.SetMaterial(green));
            Assert.ThrowsExactly<InvalidOperationException>(() => solidOnly.SetMaterial(blue));
            warm.Dispose();
            Assert.ThrowsExactly<ObjectDisposedException>(() => first.SetMaterial(orange));
            Assert.AreEqual(previous, GL.GetInteger(GetPName.CurrentProgram));
            first.Dispose();
            Assert.ThrowsExactly<ObjectDisposedException>(() => first.SetMaterial(blue));
            Check(second, blue, 10, 64, 250);
            Assert.AreEqual(ErrorCode.NoError, GL.GetError());
            rendered = true;
            window.RequestStop();
        };

        GraphicsTestHost.Run(window);
        Assert.IsTrue(rendered);
    }
}
