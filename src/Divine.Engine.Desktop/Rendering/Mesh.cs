using System.Numerics;
using System.Runtime.InteropServices;
using Divine.Engine.Rendering;
using OpenTK.Graphics.OpenGL4;

namespace Divine.Engine.Desktop.Rendering;

/// <summary>Position, color, UV and normal at locations 0 through 3. Missing normals default to zero.</summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct MeshVertex(Vector3 position, Vector3 color, Vector2 texCoord, Vector3 normal)
{
    public MeshVertex(Vector3 position, Vector3 color, Vector2 texCoord) : this(position, color, texCoord, Vector3.Zero) { }
    public MeshVertex(Vector3 position, Vector3 color) : this(position, color, Vector2.Zero) { }

    public readonly Vector3 Position = position;
    public readonly Vector3 Color = color;
    public readonly Vector2 TexCoord = texCoord;
    public readonly Vector3 Normal = normal;
}

/// <summary>Static indexed triangles owned by the creating window's OpenGL context.</summary>
public sealed class Mesh : IDisposable
{
    private readonly WindowApplication _window;
    private int _array;
    private int _vertices;
    private int _indices;

    /// <summary>Local bounds of the indexed vertices, computed once at upload.</summary>
    public BoundingBox Bounds { get; }
    public int VertexCount { get; }
    public int IndexCount { get; }
    public int TriangleCount => IndexCount / 3;

    internal Mesh(WindowApplication window, MeshVertex[] vertices, uint[] indices)
    {
        ArgumentNullException.ThrowIfNull(vertices);
        ArgumentNullException.ThrowIfNull(indices);
        if (vertices.Length < 3)
            throw new ArgumentException("A mesh needs at least three vertices.", nameof(vertices));
        if (indices.Length == 0 || indices.Length % 3 != 0)
            throw new ArgumentException("Supply three indices per triangle.", nameof(indices));

        int stride = Marshal.SizeOf<MeshVertex>();
        int vertexBytes = checked(vertices.Length * stride);
        int indexBytes = checked(indices.Length * sizeof(uint));
        foreach (ref readonly var vertex in vertices.AsSpan())
        {
            if (!IsFinite(vertex.Position) || !IsFinite(vertex.Color) || !IsFinite(vertex.Normal)
                || !float.IsFinite(vertex.TexCoord.X) || !float.IsFinite(vertex.TexCoord.Y))
                throw new ArgumentException("Positions, colors, normals and texture coordinates must be finite.", nameof(vertices));
        }
        Vector3 min = new(float.PositiveInfinity);
        Vector3 max = new(float.NegativeInfinity);
        foreach (uint index in indices)
        {
            if (index >= vertices.Length)
                throw new ArgumentOutOfRangeException(nameof(indices), index, "Index exceeds the vertex range.");
            min = Vector3.Min(min, vertices[index].Position);
            max = Vector3.Max(max, vertices[index].Position);
        }

        Bounds = new BoundingBox(min, max);
        _window = window;
        VertexCount = vertices.Length;
        IndexCount = indices.Length;
        window.RequireGraphicsContext();
        int previousArray = GL.GetInteger(GetPName.VertexArrayBinding);
        int previousBuffer = GL.GetInteger(GetPName.ArrayBufferBinding);
        try
        {
            _array = GL.GenVertexArray();
            _vertices = GL.GenBuffer();
            _indices = GL.GenBuffer();
            if (_array == 0 || _vertices == 0 || _indices == 0)
                throw new InvalidOperationException("OpenGL could not allocate mesh objects.");

            GL.BindVertexArray(_array);
            Upload(BufferTarget.ArrayBuffer, _vertices, vertexBytes, vertices);
            GL.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, stride, 0);
            GL.EnableVertexAttribArray(0);
            GL.VertexAttribPointer(1, 3, VertexAttribPointerType.Float, false, stride,
                Marshal.OffsetOf<MeshVertex>(nameof(MeshVertex.Color)));
            GL.EnableVertexAttribArray(1);
            GL.VertexAttribPointer(2, 2, VertexAttribPointerType.Float, false, stride,
                Marshal.OffsetOf<MeshVertex>(nameof(MeshVertex.TexCoord)));
            GL.EnableVertexAttribArray(2);
            GL.VertexAttribPointer(3, 3, VertexAttribPointerType.Float, false, stride,
                Marshal.OffsetOf<MeshVertex>(nameof(MeshVertex.Normal)));
            GL.EnableVertexAttribArray(3);

            // The element buffer binding belongs to the VAO. Keep it attached.
            Upload(BufferTarget.ElementArrayBuffer, _indices, indexBytes, indices);
        }
        catch
        {
            Release();
            throw;
        }
        finally
        {
            GL.BindVertexArray(previousArray);
            GL.BindBuffer(BufferTarget.ArrayBuffer, previousBuffer);
        }
    }

    private static bool IsFinite(Vector3 v) =>
        float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);

    private static void Upload<T>(BufferTarget target, int buffer, int bytes, T[] data) where T : unmanaged
    {
        GL.BindBuffer(target, buffer);
        GL.BufferData(target, bytes, data, BufferUsageHint.StaticDraw);
        GL.GetBufferParameter(target, BufferParameterName.BufferSize, out int actual);
        if (actual != bytes)
            throw new InvalidOperationException($"OpenGL allocated {actual} of {bytes} bytes for {target}.");
    }

    /// <summary>Skip the matrix upload and draw when the mesh is fully outside this pass's view.</summary>
    public bool DrawIfVisible(ShaderProgram program, string transformUniform, in Matrix4x4 localToClip)
    {
        ObjectDisposedException.ThrowIf(_array == 0, this);
        ArgumentNullException.ThrowIfNull(program);
        ArgumentException.ThrowIfNullOrWhiteSpace(transformUniform);
        _window.RequireGraphicsContext();
        if (!Bounds.IntersectsFrustum(localToClip))
            return false;

        program.SetMatrix4(transformUniform, localToClip);
        Draw();
        return true;
    }

    /// <summary>Draw with the active shader. Leaves this mesh's vertex array bound.</summary>
    public void Draw()
    {
        ObjectDisposedException.ThrowIf(_array == 0, this);
        _window.RequireGraphicsContext();
        GL.BindVertexArray(_array);
        GL.DrawElements(PrimitiveType.Triangles, IndexCount, DrawElementsType.UnsignedInt, 0);
    }

    /// <summary>Release the vertex array and both buffers before the window context closes.</summary>
    public void Dispose()
    {
        if (_array == 0)
            return;

        _window.RequireGraphicsContext();
        Release();
    }

    private void Release()
    {
        if (_array != 0)
            GL.DeleteVertexArray(_array);
        if (_indices != 0)
            GL.DeleteBuffer(_indices);
        if (_vertices != 0)
            GL.DeleteBuffer(_vertices);
        _array = _indices = _vertices = 0;
    }
}
