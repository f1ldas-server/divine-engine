using System.Numerics;
using OpenTK.Graphics.OpenGL4;

namespace Divine.Engine.Desktop.Rendering;

/// <summary>An opaque mesh and its row-vector local-to-world transform. The caller owns the mesh.</summary>
public readonly record struct ShadowCaster(Mesh Mesh, Matrix4x4 Model);

/// <summary>Reusable depth maps for one sun and a bounded set of omnidirectional point lights.</summary>
public sealed class ShadowMap : IDisposable
{
    internal const int Unit = 1;
    internal const int MaxLayers = 1 + 6 * Lighting.MaxPointLights;
    private const TextureTarget Target = TextureTarget.Texture2DArray;
    private const FramebufferTarget Framebuffer = FramebufferTarget.Framebuffer;
    private static readonly Vector3[] Faces =
        [Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitZ];

    /// <summary>Insert between the GLSL version directive and Lighting.FragmentSource.</summary>
    public static string FragmentSource { get; } = $$"""
        #define DIVINE_SHADOWS
        uniform sampler2DArrayShadow divineShadowDepth;
        uniform mat4 divineShadowVP[{{MaxLayers}}];
        uniform int divineShadowsEnabled;

        int divineFace(vec3 v)
        {
            vec3 a = abs(v);
            if (a.x >= max(a.y, a.z)) return v.x >= 0.0 ? 0 : 1;
            if (a.y >= a.z) return v.y >= 0.0 ? 2 : 3;
            return v.z >= 0.0 ? 4 : 5;
        }

        float divineVisibility(int layer, vec3 position, vec3 n)
        {
            mat4 vp = divineShadowVP[layer];
            vec4 clip = vp * vec4(position, 1.0);
            if (clip.w <= 0.0 || any(greaterThan(abs(clip.xyz), vec3(clip.w))))
                return 1.0;
            float texel = 1.0 / float(textureSize(divineShadowDepth, 0).x);
            // Offset by two projected texels along the receiver normal to reduce self-shadowing.
            float scale = length(vec3(vp[0].x, vp[1].x, vp[2].x));
            vec4 biased = vp * vec4(position + n * (4.0 * texel * clip.w / scale), 1.0);
            vec3 uvz = biased.xyz / biased.w * 0.5 + 0.5;
            float sum = 0.0;
            for (int y = -1; y <= 1; ++y)
                for (int x = -1; x <= 1; ++x)
                    sum += texture(divineShadowDepth, vec4(uvz.xy + vec2(x,y) * texel, float(layer), uvz.z));
            return sum / 9.0;
        }
        """;

    private const string Vertex = """
        #version 330 core
        layout(location = 0) in vec3 position;
        uniform mat4 transform;
        void main() { gl_Position = transform * vec4(position, 1.0); }
        """;
    private const string Fragment = """
        #version 330 core
        void main() { }
        """;

    private readonly WindowApplication _window;
    private readonly ShaderProgram _depth;
    private readonly Matrix4x4[] _transforms;
    private readonly PointLight[] _points;
    private readonly int[] _viewport = new int[4];
    private int _texture, _framebuffer, _count;
    private bool _ready;

    /// <summary>Number of caster draws submitted across all layers in the last successful pass.</summary>
    public int LastDrawCount { get; private set; }
    public int Resolution { get; }
    public int PointLightCapacity => _points.Length;
    internal DirectionalLight Sun { get; private set; }
    internal ReadOnlySpan<PointLight> Points => _points.AsSpan(0, _count);
    internal ReadOnlySpan<Matrix4x4> Transforms => _transforms.AsSpan(0, 1 + 6 * _count);

    internal ShadowMap(WindowApplication window, int resolution, int pointLightCapacity)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(resolution);
        if ((uint)pointLightCapacity > Lighting.MaxPointLights)
            throw new ArgumentOutOfRangeException(nameof(pointLightCapacity));
        _window = window;
        window.RequireGraphicsContext();
        ArgumentOutOfRangeException.ThrowIfGreaterThan(resolution, GL.GetInteger(GetPName.MaxTextureSize));
        Resolution = resolution;
        _points = new PointLight[pointLightCapacity];
        _transforms = new Matrix4x4[1 + 6 * pointLightCapacity];
        _depth = window.CreateShaderProgram(Vertex, Fragment);
        int binding = GL.GetInteger(GetPName.TextureBinding2DArray);
        int unpack = GL.GetInteger(GetPName.PixelUnpackBufferBinding);
        int draw = GL.GetInteger(GetPName.DrawFramebufferBinding);
        int read = GL.GetInteger(GetPName.ReadFramebufferBinding);
        try
        {
            _texture = GL.GenTexture();
            _framebuffer = GL.GenFramebuffer();
            if (_texture == 0 || _framebuffer == 0)
                throw new InvalidOperationException("Could not allocate shadow resources.");
            GL.BindTexture(Target, _texture);
            GL.BindBuffer(BufferTarget.PixelUnpackBuffer, 0);
            GL.TexImage3D(Target, 0, PixelInternalFormat.DepthComponent24, resolution, resolution,
                _transforms.Length, 0, PixelFormat.DepthComponent, PixelType.UnsignedInt, IntPtr.Zero);
            GL.TexParameter(Target, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
            GL.TexParameter(Target, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
            GL.TexParameter(Target, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
            GL.TexParameter(Target, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
            GL.TexParameter(Target, TextureParameterName.TextureCompareMode, (int)TextureCompareMode.CompareRefToTexture);
            GL.TexParameter(Target, TextureParameterName.TextureCompareFunc, (int)DepthFunction.Lequal);
            GL.BindFramebuffer(Framebuffer, _framebuffer);
            GL.DrawBuffer(DrawBufferMode.None);
            GL.ReadBuffer(ReadBufferMode.None);
            GL.FramebufferTextureLayer(Framebuffer, FramebufferAttachment.DepthAttachment, _texture, 0, 0);
            if (GL.CheckFramebufferStatus(Framebuffer) != FramebufferErrorCode.FramebufferComplete)
                throw new InvalidOperationException("Shadow depth framebuffer is incomplete.");
        }
        catch
        {
            Release();
            throw;
        }
        finally
        {
            GL.BindFramebuffer(FramebufferTarget.DrawFramebuffer, draw);
            GL.BindFramebuffer(FramebufferTarget.ReadFramebuffer, read);
            GL.BindTexture(Target, binding);
            GL.BindBuffer(BufferTarget.PixelUnpackBuffer, unpack);
        }
    }

    /// <summary>Replace all depth layers. Center and radius define the sun's orthographic coverage.</summary>
    public void Render(ReadOnlySpan<ShadowCaster> casters, Vector3 center, float radius,
        DirectionalLight sun = default, ReadOnlySpan<PointLight> points = default)
    {
        ObjectDisposedException.ThrowIf(_texture == 0, this);
        if (!Lighting.Finite(center))
            throw new ArgumentOutOfRangeException(nameof(center));
        if (!(radius > 0) || !float.IsFinite(1 / radius) || !float.IsFinite(radius))
            throw new ArgumentOutOfRangeException(nameof(radius));
        if (points.Length > PointLightCapacity)
            throw new ArgumentOutOfRangeException(nameof(points));
        foreach (var light in points)
            if (light.Range * 0.001f <= 0)
                throw new ArgumentException("Point lights need a positive near plane.", nameof(points));
        foreach (var caster in casters)
            ArgumentNullException.ThrowIfNull(caster.Mesh);

        _window.RequireGraphicsContext();
        _ready = false;
        Sun = sun;
        _count = points.Length;
        points.CopyTo(_points);
        _transforms[0] = Matrix4x4.Identity;
        if (sun.Direction != Vector3.Zero)
        {
            // Centered OpenGL orthographic volume, including casters on either side of the center.
            _transforms[0] = View(center, sun.Direction) * Matrix4x4.CreateScale(1 / radius, 1 / radius, -1 / radius);
        }
        for (int i = 0; i < points.Length; i++)
        {
            // 90 degree OpenGL perspective with near/far = 1/1000.
            float far = points[i].Range;
            var projection = new Matrix4x4(1, 0, 0, 0, 0, 1, 0, 0, 0, 0, -1001f / 999, -1,
                0, 0, far * (-2f / 999), 0);
            for (int face = 0; face < 6; face++)
                _transforms[1 + 6 * i + face] = View(points[i].Position, Faces[face]) * projection;
        }

        int framebuffer = GL.GetInteger(GetPName.DrawFramebufferBinding);
        int program = GL.GetInteger(GetPName.CurrentProgram);
        int array = GL.GetInteger(GetPName.VertexArrayBinding);
        GL.GetInteger(GetPName.Viewport, _viewport);
        bool test = GL.IsEnabled(EnableCap.DepthTest);
        bool cull = GL.IsEnabled(EnableCap.CullFace);
        bool scissor = GL.IsEnabled(EnableCap.ScissorTest);
        bool mask = GL.GetBoolean(GetPName.DepthWritemask);
        var function = (DepthFunction)GL.GetInteger(GetPName.DepthFunc);
        double clear = GL.GetDouble(GetPName.DepthClearValue);
        try
        {
            GL.BindFramebuffer(FramebufferTarget.DrawFramebuffer, _framebuffer);
            GL.Viewport(0, 0, Resolution, Resolution);
            GL.Disable(EnableCap.CullFace);
            GL.Disable(EnableCap.ScissorTest);
            GL.Enable(EnableCap.DepthTest);
            GL.DepthMask(true);
            GL.DepthFunc(DepthFunction.Less);
            GL.ClearDepth(1.0);
            int draws = 0;
            for (int layer = sun.Direction == Vector3.Zero ? 1 : 0; layer < Transforms.Length; layer++)
            {
                GL.FramebufferTextureLayer(FramebufferTarget.DrawFramebuffer, FramebufferAttachment.DepthAttachment,
                    _texture, 0, layer);
                GL.Clear(ClearBufferMask.DepthBufferBit);
                foreach (var caster in casters)
                {
                    // A caster outside the camera can still block this light.
                    if (caster.Mesh.DrawIfVisible(_depth, "transform", caster.Model * _transforms[layer]))
                        draws++;
                }
            }
            LastDrawCount = draws;
            _ready = true;
        }
        finally
        {
            GL.BindFramebuffer(FramebufferTarget.DrawFramebuffer, framebuffer);
            GL.Viewport(_viewport[0], _viewport[1], _viewport[2], _viewport[3]);
            GL.UseProgram(program);
            GL.BindVertexArray(array);
            GL.DepthMask(mask);
            GL.DepthFunc(function);
            GL.ClearDepth(clear);
            if (!test) GL.Disable(EnableCap.DepthTest);
            if (cull) GL.Enable(EnableCap.CullFace);
            if (scissor) GL.Enable(EnableCap.ScissorTest);
        }
    }

    private static Matrix4x4 View(Vector3 position, Vector3 direction)
    {
        Vector3 up = MathF.Abs(direction.Y) > 0.99f ? Vector3.UnitZ : Vector3.UnitY;
        return Matrix4x4.CreateTranslation(-position) * Matrix4x4.CreateLookAt(Vector3.Zero, direction, up);
    }

    internal void Validate(WindowApplication window)
    {
        ObjectDisposedException.ThrowIf(_texture == 0, this);
        if (_window != window || !_ready)
            throw new InvalidOperationException("Render the shadow map on this window before binding it.");
    }

    internal void Bind()
    {
        var previous = (TextureUnit)GL.GetInteger(GetPName.ActiveTexture);
        GL.ActiveTexture(TextureUnit.Texture0 + Unit);
        GL.BindTexture(Target, _texture);
        GL.ActiveTexture(previous);
    }

    public void Dispose()
    {
        if (_texture == 0)
            return;
        _window.RequireGraphicsContext();
        Release();
    }

    private void Release()
    {
        _depth.Dispose();
        if (_framebuffer != 0) GL.DeleteFramebuffer(_framebuffer);
        if (_texture != 0) GL.DeleteTexture(_texture);
        _texture = _framebuffer = 0;
    }
}
