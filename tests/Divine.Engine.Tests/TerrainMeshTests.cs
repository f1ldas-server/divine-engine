using System.Numerics;
using Divine.Engine.Desktop;
using Divine.Engine.Desktop.Rendering;
using Divine.Engine.Terrain;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenTK.Graphics.OpenGL4;

namespace Divine.Engine.Tests;

[TestClass]
public sealed class TerrainMeshTests
{
    private static TerrainChunkGrid Grid(int cells = 7, double spacing = 0.3) =>
        new(new TerrainNoise(42, 0.07, 5), cells, spacing);

    [TestMethod]
    public void LocalPositionsHeightsUvsAndBoundsMatchTheChunk()
    {
        var chunk = Grid().Generate(new(-5, 3));
        var mesh = new TerrainMesh(chunk, 12);
        Assert.AreEqual(chunk.Coordinate, mesh.Coordinate);
        Assert.AreEqual(chunk.OriginX, mesh.OriginX);
        Assert.AreEqual(chunk.OriginZ, mesh.OriginZ);
        Assert.AreEqual(12f, mesh.HeightScale);
        Assert.AreEqual(64, mesh.Vertices.Length);
        float min = float.MaxValue, max = float.MinValue;
        for (int z = 0; z < 8; z++)
        for (int x = 0; x < 8; x++)
        {
            var v = mesh.Vertices[z * 8 + x];
            float y = (float)(chunk[x, z] * 12);
            Assert.AreEqual(new Vector3((float)(x * 0.3), y, (float)(z * 0.3)), v.Position);
            Assert.AreEqual(new Vector2(x / 7f, z / 7f), v.TexCoord);
            Assert.AreEqual(1f, v.Normal.Length(), 1e-6f);
            Assert.IsGreaterThan(0f, v.Normal.Y);
            min = Math.Min(min, y);
            max = Math.Max(max, y);
        }
        Assert.AreEqual(new Vector3(0, min, 0), mesh.Bounds.Min);
        Assert.AreEqual(new Vector3(2.1f, max, 2.1f), mesh.Bounds.Max);
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(7)]
    public void TrianglesCoverEachCellOnceAndFaceUp(int cells)
    {
        var mesh = new TerrainMesh(Grid(cells, 2).Generate(default));
        Assert.AreEqual(2 * cells * cells, mesh.TriangleCount);
        Assert.AreEqual(6 * cells * cells, mesh.Indices.Length);
        var used = new HashSet<uint>();
        float area = 0;
        for (int i = 0; i < mesh.Indices.Length; i += 3)
        {
            var a = mesh.Vertices[(int)mesh.Indices[i]].Position;
            var b = mesh.Vertices[(int)mesh.Indices[i + 1]].Position;
            var c = mesh.Vertices[(int)mesh.Indices[i + 2]].Position;
            float twiceArea = Vector3.Cross(b - a, c - a).Y;
            Assert.AreEqual(4f, twiceArea);
            area += twiceArea / 2;
            for (int j = 0; j < 3; j++)
                used.Add(mesh.Indices[i + j]);
        }
        Assert.AreEqual(4f * cells * cells, area);
        Assert.HasCount(mesh.Vertices.Length, used);
    }

    [TestMethod]
    public void ZeroHeightScaleProducesAPlane()
    {
        var mesh = new TerrainMesh(Grid().Generate(new(-3, 5)), 0);
        foreach (var vertex in mesh.Vertices)
        {
            Assert.AreEqual(0f, vertex.Position.Y);
            Assert.AreEqual(Vector3.UnitY, vertex.Normal);
        }
    }

    [TestMethod]
    public void NormalUsesScaledHeightAndPhysicalCellSpacing()
    {
        var chunk = Grid(2, 2.5).Generate(default);
        var mesh = new TerrainMesh(chunk, 17);
        var expected = Vector3.Normalize(new Vector3((float)(chunk[0, 1] - chunk[2, 1]) * 17,
            5, (float)(chunk[1, 0] - chunk[1, 2]) * 17));
        Assert.AreEqual(0f, Vector3.Distance(expected, mesh.Vertices[4].Normal), 1e-6f);
    }

    [TestMethod]
    [DataRow(-1, -1)]
    [DataRow(1000000000, -1500000000)]
    public void IndependentMeshesShareHeightsAndNormalsAcrossEdgesAndCorners(int x, int z)
    {
        var grid = Grid();
        var a = new TerrainMesh(grid.Generate(new(x, z)), 30);
        var right = new TerrainMesh(grid.Generate(new(x + 1, z)), 30);
        var down = new TerrainMesh(grid.Generate(new(x, z + 1)), 30);
        var diagonal = new TerrainMesh(grid.Generate(new(x + 1, z + 1)), 30);
        var width = (float)grid.ChunkSize;
        for (int i = 0; i < 8; i++)
        {
            var east = a.Vertices[i * 8 + 7];
            var west = right.Vertices[i * 8];
            Assert.AreEqual(east.Position, west.Position + width * Vector3.UnitX);
            Assert.AreEqual(east.Normal, west.Normal);
            var south = a.Vertices[56 + i];
            var north = down.Vertices[i];
            Assert.AreEqual(south.Position, north.Position + width * Vector3.UnitZ);
            Assert.AreEqual(south.Normal, north.Normal);
        }
        Assert.AreEqual(a.Vertices[^1].Normal, diagonal.Vertices[0].Normal);
        Assert.AreEqual(a.Vertices[^1].Position.Y, diagonal.Vertices[0].Position.Y);
    }

    [TestMethod]
    public void DenseChunksUseTheFullIndexRange()
    {
        var mesh = new TerrainMesh(Grid(256, 1).Generate(default));
        Assert.AreEqual(66049, mesh.Vertices.Length);
        Assert.AreEqual(66048u, mesh.Indices[^1]);
        Assert.AreEqual(131072, mesh.TriangleCount);
    }

    [TestMethod]
    public void InvalidScaleSpacingAndMissingBorderSamplesAreRejected()
    {
        var chunk = Grid().Generate(default);
        Assert.ThrowsExactly<ArgumentNullException>(() => new TerrainMesh(null!));
        foreach (float invalid in new[] { -1f, float.NaN, float.PositiveInfinity })
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new TerrainMesh(chunk, invalid));
        var tiny = Grid(2, 1e-50).Generate(default);
        var huge = new TerrainChunkGrid(new TerrainNoise(0, 1e-40), 2, 2e38).Generate(default);
        var edge = new TerrainChunkGrid(new TerrainNoise(0, 1L << 50), 1).Generate(new(2, 0));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new TerrainMesh(tiny));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new TerrainMesh(huge));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new TerrainMesh(edge));
    }

    [TestMethod, TestCategory("GPU"), DoNotParallelize]
    public void UploadPreservesGeometryNormalsAndTextureCoordinates()
    {
        var surface = new TerrainMesh(Grid(2, 1).Generate(default), 0);
        var window = new WindowApplication("Terrain upload", 320, 240);
        Mesh? mesh = null;
        ShaderProgram? shader = null;
        bool rendered = false;
        window.GraphicsInitialized += () =>
        {
            mesh = window.CreateTerrainMesh(surface);
            Assert.AreEqual(surface.Bounds.Min, mesh.Bounds.Min);
            Assert.AreEqual(surface.Bounds.Max, mesh.Bounds.Max);
            Assert.AreEqual(surface.TriangleCount, mesh.TriangleCount);
            shader = window.CreateShaderProgram("""
                #version 330 core
                layout(location = 0) in vec3 position;
                layout(location = 2) in vec2 uv;
                layout(location = 3) in vec3 normal;
                out vec3 value;
                void main() {
                    gl_Position = vec4(position.xz - 1.0, 0, 1);
                    value = vec3(uv, normal.y);
                }
                """, """
                #version 330 core
                in vec3 value;
                out vec4 color;
                void main() { color = vec4(value, 1); }
                """);
        };
        window.Rendering += (w, h) =>
        {
            shader!.Use();
            mesh!.Draw();
            var pixel = new byte[4];
            GL.ReadPixels(w / 4, h * 3 / 4, 1, 1, PixelFormat.Rgba, PixelType.UnsignedByte, pixel);
            Assert.IsTrue(Math.Abs(pixel[0] - 64) <= 2 && Math.Abs(pixel[1] - 191) <= 2);
            Assert.AreEqual((byte)255, pixel[2]);
            Assert.AreEqual(ErrorCode.NoError, GL.GetError());
            rendered = true;
            window.RequestStop();
        };
        window.GraphicsShutdown += () =>
        {
            mesh?.Dispose();
            shader?.Dispose();
        };
        GraphicsTestHost.Run(window);
        Assert.IsTrue(rendered);
    }
}
