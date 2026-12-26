using System.Numerics;
using Divine.Engine.Desktop;
using Divine.Engine.Desktop.Rendering;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenTK.Graphics.OpenGL4;

namespace Divine.Engine.Tests;

[TestClass]
public sealed class MeshTests
{
    private static MeshVertex[] Quad() =>
    [
        new(new Vector3(-1, -1, 0), Vector3.One),
        new(new Vector3(1, -1, 0), Vector3.One),
        new(new Vector3(1, 1, 0), Vector3.One),
        new(new Vector3(-1, 1, 0), Vector3.One)
    ];

    [TestMethod]
    public void InvalidTopologyFailsBeforeUpload()
    {
        var window = new WindowApplication("Test", 320, 240);
        Assert.ThrowsExactly<ArgumentNullException>(() => window.CreateMesh(null!, [0, 1, 2]));
        Assert.ThrowsExactly<ArgumentNullException>(() => window.CreateMesh(Quad(), null!));
        Assert.ThrowsExactly<ArgumentException>(() => window.CreateMesh([], [0, 1, 2]));
        Assert.ThrowsExactly<ArgumentException>(() => window.CreateMesh(Quad(), []));
        Assert.ThrowsExactly<ArgumentException>(() => window.CreateMesh(Quad(), [0, 1, 2, 3]));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => window.CreateMesh(Quad(), [0, 1, 4]));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => window.CreateMesh(Quad(), [0, 1, uint.MaxValue]));
    }

    [TestMethod]
    public void NonFiniteVertexComponentsFailBeforeUpload()
    {
        var window = new WindowApplication("Test", 320, 240);
        var vertices = Quad();
        vertices[2] = new(new Vector3(1, float.NaN, 0), Vector3.One);
        Assert.ThrowsExactly<ArgumentException>(() => window.CreateMesh(vertices, [0, 1, 2]));
        vertices[2] = new(Vector3.Zero, new Vector3(float.PositiveInfinity, 0, 0));
        Assert.ThrowsExactly<ArgumentException>(() => window.CreateMesh(vertices, [0, 1, 2]));
    }

    [TestMethod]
    public void ValidUploadNeedsTheOwningContext()
    {
        var window = new WindowApplication("Test", 320, 240);
        Assert.ThrowsExactly<InvalidOperationException>(() => window.CreateMesh(Quad(), [0, 1, 2]));
    }

    [TestMethod, TestCategory("GPU"), DoNotParallelize]
    public void IndexedDrawReusesBuffersAndReleasesResources()
    {
        var window = new WindowApplication("Mesh check", 320, 240);
        Mesh? mesh = null;
        ShaderProgram? program = null;
        int array = 0, elements = 0;
        window.GraphicsInitialized += () =>
        {
            program = window.CreateShaderProgram("""
                #version 330 core
                layout(location = 0) in vec3 position;
                void main() { gl_Position = vec4(position, 1.0); }
                """, """
                #version 330 core
                out vec4 color;
                void main() { color = vec4(1.0); }
                """);
            mesh = window.CreateMesh(Quad(), [0, 1, 2, 0, 2, 3]);
            Assert.AreEqual(4, mesh.VertexCount);
            Assert.AreEqual(6, mesh.IndexCount);
            Assert.AreEqual(2, mesh.TriangleCount);
        };
        window.Rendering += (_, _) =>
        {
            program!.Use();
            mesh!.Draw();
            array = GL.GetInteger(GetPName.VertexArrayBinding);
            elements = GL.GetInteger(GetPName.ElementArrayBufferBinding);
            Assert.IsTrue(GL.IsVertexArray(array));
            Assert.IsTrue(GL.IsBuffer(elements));
            using (var other = window.CreateMesh(Quad(), [0, 2, 3]))
            {
                Assert.AreEqual(array, GL.GetInteger(GetPName.VertexArrayBinding));
                Assert.AreEqual(elements, GL.GetInteger(GetPName.ElementArrayBufferBinding));
                other.Draw();
                Assert.AreNotEqual(array, GL.GetInteger(GetPName.VertexArrayBinding));
                mesh.Draw();
                Assert.AreEqual(array, GL.GetInteger(GetPName.VertexArrayBinding));
                Assert.AreEqual(elements, GL.GetInteger(GetPName.ElementArrayBufferBinding));
            }
            Assert.AreEqual(ErrorCode.NoError, GL.GetError());
            window.RequestStop();
        };
        window.GraphicsShutdown += () =>
        {
            mesh?.Dispose();
            program?.Dispose();
            Assert.IsFalse(GL.IsVertexArray(array));
            Assert.IsFalse(GL.IsBuffer(elements));
            Assert.AreEqual(ErrorCode.NoError, GL.GetError());
        };

        GraphicsTestHost.Run(window);
        Assert.AreNotEqual(0, array);
        mesh!.Dispose();
        Assert.ThrowsExactly<ObjectDisposedException>(mesh.Draw);
    }
}
