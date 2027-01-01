using System.Numerics;
using Divine.Engine.Desktop;
using Divine.Engine.Desktop.Rendering;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenTK.Graphics.OpenGL4;

namespace Divine.Engine.Tests;

[TestClass]
public sealed class TextureTests
{
    [TestMethod]
    public void InvalidPixelsFailBeforeUpload()
    {
        var window = new WindowApplication("Test", 320, 240);
        Assert.ThrowsExactly<ArgumentNullException>(() => window.CreateTexture2D(1, 1, null!));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => window.CreateTexture2D(0, 1, []));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => window.CreateTexture2D(1, -1, []));
        Assert.ThrowsExactly<ArgumentException>(() => window.CreateTexture2D(int.MaxValue, int.MaxValue, []));
        Assert.ThrowsExactly<ArgumentException>(() => window.CreateTexture2D(1, 1, new byte[5]));
        Assert.ThrowsExactly<ArgumentException>(() => window.CreateTexture2D(2, 1, new byte[4]));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() =>
            window.CreateTexture2D(1, 1, new byte[4], (TextureFilter)42));
    }

    [TestMethod]
    public void TextureCoordinatesAreOptionalAndFinite()
    {
        var window = new WindowApplication("Test", 320, 240);
        var plain = new MeshVertex(Vector3.Zero, Vector3.One);
        Assert.AreEqual(Vector2.Zero, plain.TexCoord);
        foreach (var uv in new[] { new Vector2(0, float.NaN), new Vector2(float.PositiveInfinity, 0) })
        {
            var vertex = new MeshVertex(Vector3.One, Vector3.One, uv);
            Assert.ThrowsExactly<ArgumentException>(() => window.CreateMesh([plain, vertex, plain], [0, 1, 2]));
        }
    }

    [TestMethod]
    public void LoadingAndUploadRequireTheCurrentContext()
    {
        var window = new WindowApplication("Test", 320, 240);
        Assert.ThrowsExactly<InvalidOperationException>(() => window.CreateTexture2D(1, 1, new byte[4]));
        Assert.ThrowsExactly<ArgumentNullException>(() => window.LoadTexture2D(null!));
        using var stream = new MemoryStream();
        Assert.ThrowsExactly<InvalidOperationException>(() => window.LoadTexture2D(stream));
        stream.Close();
        Assert.ThrowsExactly<ArgumentException>(() => window.LoadTexture2D(stream));
    }

    [TestMethod, TestCategory("GPU"), DoNotParallelize]
    public void SamplesImageOnSecondUnitAndReleasesTexture()
    {
        var window = new WindowApplication("Texture check", 320, 240);
        Texture2D? image = null;
        Mesh? quad = null;
        ShaderProgram? program = null;
        int handle = 0;
        window.GraphicsInitialized += () =>
        {
            program = window.CreateShaderProgram("""
                #version 330 core
                layout(location = 0) in vec3 position;
                layout(location = 2) in vec2 texCoord;
                out vec2 uv;
                void main() { gl_Position = vec4(position, 1.0); uv = texCoord; }
                """, """
                #version 330 core
                in vec2 uv;
                uniform sampler2D picture;
                out vec4 color;
                void main() { color = texture(picture, uv); }
                """);
            quad = window.CreateMesh([
                new(new Vector3(-1, 1, 0), Vector3.One, Vector2.Zero),
                new(new Vector3(-1, -1, 0), Vector3.One, Vector2.UnitY),
                new(new Vector3(1, -1, 0), Vector3.One, Vector2.One),
                new(new Vector3(1, 1, 0), Vector3.One, Vector2.UnitX)
            ], [0, 1, 2, 0, 2, 3]);

            using var raw = window.CreateTexture2D(1, 1, [12, 34, 56, 78]);
            program.SetTexture("picture", raw);
            int previous = GL.GetInteger(GetPName.TextureBinding2D);
            GL.PixelStore(PixelStoreParameter.UnpackRowLength, 9);
            // Two rows of RGBA pixels. Red and green above blue and translucent yellow.
            using var stream = new MemoryStream(Convert.FromBase64String(
                "iVBORw0KGgoAAAANSUhEUgAAAAIAAAACCAYAAABytg0kAAAAGElEQVQI1wXBgQEAAATAoPjc5VMiaUfiHj9uBn9g2Bh+AAAAAElFTkSuQmCC"));
            image = window.LoadTexture2D(stream, TextureFilter.Nearest);
            Assert.IsTrue(stream.CanRead);
            Assert.AreEqual(2, image.Width);
            Assert.AreEqual(2, image.Height);
            Assert.AreEqual(previous, GL.GetInteger(GetPName.TextureBinding2D));
            Assert.AreEqual(9, GL.GetInteger(GetPName.UnpackRowLength));
            GL.PixelStore(PixelStoreParameter.UnpackRowLength, 0);
            Assert.ThrowsExactly<ArgumentException>(() => program.SetFloat("picture", 1));
            Assert.ThrowsExactly<ArgumentException>(() => program.SetTexture("missing", image));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => program.SetTexture("picture", image, -1));
            int limit = GL.GetInteger(GetPName.MaxCombinedTextureImageUnits);
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => program.SetTexture("picture", image, limit));
            program.SetTexture("picture", image, 1);
            Assert.AreEqual((int)TextureUnit.Texture0, GL.GetInteger(GetPName.ActiveTexture));
            GL.ActiveTexture(TextureUnit.Texture1);
            handle = GL.GetInteger(GetPName.TextureBinding2D);
            Assert.IsTrue(GL.IsTexture(handle));
            var rgba = new byte[16];
            GL.GetTexImage(TextureTarget.Texture2D, 0, PixelFormat.Rgba, PixelType.UnsignedByte, rgba);
            Assert.AreEqual((byte)128, rgba[15]);
            GL.ActiveTexture(TextureUnit.Texture0);
        };
        window.Rendering += (width, height) =>
        {
            quad!.Draw();
            // OpenGL reads the framebuffer from the bottom left.
            void Check(int x, int y, byte red, byte green, byte blue)
            {
                var pixel = new byte[4];
                GL.ReadPixels(x, y, 1, 1, PixelFormat.Rgba, PixelType.UnsignedByte, pixel);
                CollectionAssert.AreEqual(new byte[] { red, green, blue }, pixel[..3]);
            }
            Check(width / 4, 3 * height / 4, 255, 0, 0);
            Check(3 * width / 4, 3 * height / 4, 0, 255, 0);
            Check(width / 4, height / 4, 0, 0, 255);
            Check(3 * width / 4, height / 4, 255, 255, 0);
            Assert.ThrowsExactly<ArgumentException>(() => image!.Update(new byte[15]));
            int previous = GL.GetInteger(GetPName.TextureBinding2D);
            GL.PixelStore(PixelStoreParameter.UnpackRowLength, 9);
            image!.Update([12, 34, 56, 255, 0, 0, 0, 255, 0, 0, 0, 255, 65, 43, 21, 255]);
            Assert.AreEqual(previous, GL.GetInteger(GetPName.TextureBinding2D));
            Assert.AreEqual(9, GL.GetInteger(GetPName.UnpackRowLength));
            GL.PixelStore(PixelStoreParameter.UnpackRowLength, 0);
            quad.Draw();
            Check(width / 4, 3 * height / 4, 12, 34, 56);
            Check(3 * width / 4, height / 4, 65, 43, 21);
            Assert.AreEqual(ErrorCode.NoError, GL.GetError());
            window.RequestStop();
        };
        window.GraphicsShutdown += () =>
        {
            image?.Dispose();
            quad?.Dispose();
            if (image != null)
                Assert.ThrowsExactly<ObjectDisposedException>(() => program!.SetTexture("picture", image));
            program?.Dispose();
            Assert.IsFalse(GL.IsTexture(handle));
        };

        GraphicsTestHost.Run(window);
        Assert.AreNotEqual(0, handle);
        image!.Dispose();
        Assert.ThrowsExactly<ObjectDisposedException>(() => image.Update(new byte[16]));
    }
}
