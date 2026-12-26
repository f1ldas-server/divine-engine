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

/// <summary>Per-copy matrix at GLSL locations 4–7 and optional shader data at location 8.</summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct MeshInstance(Matrix4x4 transform, Vector4 data = default)
{
    public readonly Matrix4x4 Transform = transform;
    public readonly Vector4 Data = data;
}

/// <summary>Static indexed triangles owned by the creating window's OpenGL context.</summary>
public sealed class Mesh : IDisposable
{
    private readonly WindowApplication _window;
    private int _array;
    private int _vertices;
    private int _indices;
    private int _instanceArray;
    private int _instanceBuffer;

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
            ConfigureVertices(stride);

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

    private static void ConfigureVertices(int stride)
    {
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
    }

    private static bool IsFinite(Vector3 v) =>
        float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);

    private static void Upload<T>(BufferTarget target, int buffer, int bytes, T[] data,
        BufferUsageHint usage = BufferUsageHint.StaticDraw) where T : unmanaged
    {
        GL.BindBuffer(target, buffer);
        GL.BufferData(target, bytes, data, usage);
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

    /// <summary>Submit the first count instances in one indexed draw with the active shader.</summary>
    public void DrawInstanced(MeshInstance[] instances, int count)
    {
        ObjectDisposedException.ThrowIf(_array == 0, this);
        ArgumentNullException.ThrowIfNull(instances);
        if ((uint)count > (uint)instances.Length)
            throw new ArgumentOutOfRangeException(nameof(count));

        _window.RequireGraphicsContext();
        if (count == 0)
            return;

        int stride = Marshal.SizeOf<MeshInstance>();
        int bytes = checked(count * stride);
        int previousBuffer = GL.GetInteger(GetPName.ArrayBufferBinding);
        try
        {
            if (_instanceArray == 0)
                CreateInstanceArray(stride);

            // Stream just the populated prefix. The caller can reuse its array on the next frame.
            Upload(BufferTarget.ArrayBuffer, _instanceBuffer, bytes, instances, BufferUsageHint.StreamDraw);
            GL.BindVertexArray(_instanceArray);
            GL.DrawElementsInstanced(PrimitiveType.Triangles, IndexCount, DrawElementsType.UnsignedInt,
                IntPtr.Zero, count);
        }
        finally
        {
            GL.BindBuffer(BufferTarget.ArrayBuffer, previousBuffer);
        }
    }

    private void CreateInstanceArray(int stride)
    {
        // Share geometry while keeping divisors and enabled attributes off the ordinary VAO.
        int previousArray = GL.GetInteger(GetPName.VertexArrayBinding);
        try
        {
            _instanceArray = GL.GenVertexArray();
            _instanceBuffer = GL.GenBuffer();
            if (_instanceArray == 0 || _instanceBuffer == 0)
                throw new InvalidOperationException("OpenGL could not allocate instance objects.");

            GL.BindVertexArray(_instanceArray);
            GL.BindBuffer(BufferTarget.ArrayBuffer, _vertices);
            ConfigureVertices(Marshal.SizeOf<MeshVertex>());
            GL.BindBuffer(BufferTarget.ElementArrayBuffer, _indices);
            GL.BindBuffer(BufferTarget.ArrayBuffer, _instanceBuffer);
            // System.Numerics rows become GLSL columns, followed by one custom vec4.
            for (int i = 0; i < 5; i++)
            {
                GL.VertexAttribPointer(4 + i, 4, VertexAttribPointerType.Float, false, stride, i * 4 * sizeof(float));
                GL.EnableVertexAttribArray(4 + i);
                GL.VertexAttribDivisor(4 + i, 1);
            }
        }
        catch
        {
            ReleaseInstances();
            throw;
        }
        finally
        {
            GL.BindVertexArray(previousArray);
        }
    }

    private void ReleaseInstances()
    {
        if (_instanceArray != 0)
            GL.DeleteVertexArray(_instanceArray);
        if (_instanceBuffer != 0)
            GL.DeleteBuffer(_instanceBuffer);
        _instanceArray = _instanceBuffer = 0;
    }

    /// <summary>Release all geometry and instance resources before the window context closes.</summary>
    public void Dispose()
    {
        if (_array == 0)
            return;

        _window.RequireGraphicsContext();
        Release();
    }

    private void Release()
    {
        ReleaseInstances();
        if (_array != 0)
            GL.DeleteVertexArray(_array);
        if (_indices != 0)
            GL.DeleteBuffer(_indices);
        if (_vertices != 0)
            GL.DeleteBuffer(_vertices);
        _array = _indices = _vertices = 0;
    }
}
