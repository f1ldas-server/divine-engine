using System.Numerics;
using Divine.Engine.Desktop;
using Divine.Engine.Desktop.Rendering;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenTK.Graphics.OpenGL4;

namespace Divine.Engine.Tests;

[TestClass]
public sealed class InstancingTests
{
    [TestMethod, TestCategory("GPU"), DoNotParallelize]
    public void BatchUsesIndependentMatricesAndDataAndLeavesOrdinaryDrawsIntact()
    {
        const string vertex = """
            #version 330 core
            layout(location = 0) in vec3 position;
            layout(location = 4) in mat4 transform;
            layout(location = 8) in vec4 data;
            out vec4 tint;
            void main()
            {
                gl_Position = transform * vec4(position, 1.0);
                tint = data;
            }
            """;
        const string ordinary = """
            #version 330 core
            layout(location = 0) in vec3 position;
            out vec4 tint;
            void main()
            {
                gl_Position = vec4(position, 1.0);
                tint = vec4(1);
            }
            """;
        const string fragment = """
            #version 330 core
            in vec4 tint;
            out vec4 color;
            void main() { color = tint; }
            """;

        var window = new WindowApplication("Instancing check", 320, 240);
        bool rendered = false;
        window.Rendering += (width, height) =>
        {
            using var shader = window.CreateShaderProgram(vertex, fragment);
            using var single = window.CreateShaderProgram(ordinary, fragment);
            using var quad = window.CreateMesh([
                new(new Vector3(-1, -1, 0), Vector3.One), new(new Vector3(1, -1, 0), Vector3.One),
                new(new Vector3(1, 1, 0), Vector3.One), new(new Vector3(-1, 1, 0), Vector3.One)
            ], [0, 1, 2, 0, 2, 3]);

            void Check(int x, byte r, byte g, byte b)
            {
                var pixel = new byte[4];
                GL.ReadPixels(x, height / 2, 1, 1, PixelFormat.Rgba, PixelType.UnsignedByte, pixel);
                CollectionAssert.AreEqual(new byte[] { r, g, b }, pixel[..3]);
            }

            single.Use();
            quad.Draw();
            int original = GL.GetInteger(GetPName.VertexArrayBinding);
            int indices = GL.GetInteger(GetPName.ElementArrayBufferBinding);
            var scale = Matrix4x4.CreateScale(0.25f, 0.5f, 1);
            MeshInstance[] batch = [
                new(scale * Matrix4x4.CreateTranslation(-0.5f, 0, 0), new(1, 0, 0, 1)),
                new(scale * Matrix4x4.CreateTranslation(0.5f, 0, 0), new(0, 1, 0, 1))
            ];
            shader.Use();
            Assert.ThrowsExactly<ArgumentNullException>(() => quad.DrawInstanced(null!, 1));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => quad.DrawInstanced(batch, -1));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => quad.DrawInstanced(batch, 3));
            quad.DrawInstanced([], 0);
            Assert.AreEqual(original, GL.GetInteger(GetPName.VertexArrayBinding));

            int sentinel = GL.GenBuffer();
            try
            {
                GL.BindBuffer(BufferTarget.ArrayBuffer, sentinel);
                quad.DrawInstanced(batch, 1);
                int array = GL.GetInteger(GetPName.VertexArrayBinding);
                Assert.AreNotEqual(original, array);
                Assert.AreEqual(sentinel, GL.GetInteger(GetPName.ArrayBufferBinding));
                Assert.AreEqual(indices, GL.GetInteger(GetPName.ElementArrayBufferBinding));
                // GL_VERTEX_ATTRIB_ARRAY_BUFFER_BINDING is missing from OpenTK 4.9.4's parameter enum.
                const VertexAttribParameter bufferBinding = (VertexAttribParameter)0x889F;
                GL.GetVertexAttrib(8, bufferBinding, out int buffer);
                Assert.IsTrue(GL.IsBuffer(buffer));
                Check(width / 4, 255, 0, 0);
                Check(3 * width / 4, 255, 255, 255);

                batch[0] = new MeshInstance(batch[0].Transform, new(0, 0, 1, 1));
                quad.DrawInstanced(batch, 2);
                Assert.AreEqual(array, GL.GetInteger(GetPName.VertexArrayBinding));
                GL.GetVertexAttrib(8, bufferBinding, out int reused);
                Assert.AreEqual(buffer, reused);
                Check(width / 4, 0, 0, 255);
                Check(width / 2, 255, 255, 255);
                Check(3 * width / 4, 0, 255, 0);

                single.Use();
                quad.Draw();
                Assert.AreEqual(original, GL.GetInteger(GetPName.VertexArrayBinding));
                Check(width / 4, 255, 255, 255);
                quad.Dispose();
                Assert.IsFalse(GL.IsVertexArray(array));
                Assert.IsFalse(GL.IsBuffer(buffer));
                Assert.ThrowsExactly<ObjectDisposedException>(() => quad.DrawInstanced(batch, 0));
                Assert.AreEqual(ErrorCode.NoError, GL.GetError());
            }
            finally
            {
                GL.DeleteBuffer(sentinel);
            }
            rendered = true;
            window.RequestStop();
        };

        GraphicsTestHost.Run(window);
        Assert.IsTrue(rendered);
    }
}
