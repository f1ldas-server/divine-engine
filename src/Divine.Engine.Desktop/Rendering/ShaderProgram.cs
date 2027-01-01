using System.Numerics;
using OpenTK.Graphics.OpenGL4;

namespace Divine.Engine.Desktop.Rendering;

/// <summary>A linked shader program owned by one window's OpenGL context.</summary>
public sealed class ShaderProgram : IDisposable
{
    private readonly WindowApplication _window;
    private readonly Dictionary<string, int> _floats = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _vectors = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _samplers = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _matrices = new(StringComparer.Ordinal);
    private readonly int _baseColor = -1;
    private readonly bool _invalidMaterial;
    private readonly int _unitCount;
    private LightUniforms? _lights;
    private int _handle;

    internal ShaderProgram(WindowApplication window, string vertexSource, string fragmentSource, string? geometrySource = null)
    {
        ValidateSource(vertexSource, nameof(vertexSource));
        ValidateSource(fragmentSource, nameof(fragmentSource));
        if (geometrySource != null)
            ValidateSource(geometrySource, nameof(geometrySource));
        _window = window;
        window.RequireGraphicsContext();

        _unitCount = GL.GetInteger(GetPName.MaxCombinedTextureImageUnits);
        _handle = GL.CreateProgram();
        if (_handle == 0)
            throw new InvalidOperationException("OpenGL could not create a shader program.");

        try
        {
            int vertex = CompileAndAttach(ShaderType.VertexShader, vertexSource);
            int geometry = geometrySource == null ? 0 : CompileAndAttach(ShaderType.GeometryShader, geometrySource);
            int fragment = CompileAndAttach(ShaderType.FragmentShader, fragmentSource);
            GL.LinkProgram(_handle);
            GL.GetProgram(_handle, GetProgramParameterName.LinkStatus, out int linked);
            if (linked == 0)
                throw new InvalidOperationException($"Shader program link failed: {GL.GetProgramInfoLog(_handle)}");

            GL.DetachShader(_handle, vertex);
            if (geometry != 0)
                GL.DetachShader(_handle, geometry);
            GL.DetachShader(_handle, fragment);
            GL.GetProgram(_handle, GetProgramParameterName.ActiveUniforms, out int count);
            for (int i = 0; i < count; i++)
            {
                string name = GL.GetActiveUniform(_handle, i, out int size, out var type);
                if (size != 1 || name.Contains('['))
                    continue;

                // Only SetMaterial reserves these names. Other shader APIs remain unrestricted.
                if (name == "baseColor" && type == ActiveUniformType.FloatVec4)
                    _baseColor = GL.GetUniformLocation(_handle, name);
                if ((name == "baseTexture" && type != ActiveUniformType.Sampler2D)
                    || (name == "useBaseTexture" && type != ActiveUniformType.Float))
                    _invalidMaterial = true;

                var locations = type switch
                {
                    ActiveUniformType.Float => _floats,
                    ActiveUniformType.FloatVec3 => _vectors,
                    ActiveUniformType.Sampler2D => _samplers,
                    ActiveUniformType.FloatMat4 => _matrices,
                    _ => null
                };
                if (locations != null)
                {
                    int location = GL.GetUniformLocation(_handle, name);
                    if (location >= 0)
                        locations.Add(name, location);
                }
            }
        }
        catch
        {
            GL.DeleteProgram(_handle);
            throw;
        }
    }

    private static void ValidateSource(string source, string parameter)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source, parameter);
        if (source.Contains('\0'))
            throw new ArgumentException("GLSL source cannot contain a null character.", parameter);
    }

    private int CompileAndAttach(ShaderType stage, string source)
    {
        int shader = GL.CreateShader(stage);
        if (shader == 0)
            throw new InvalidOperationException($"OpenGL could not create {stage}.");

        try
        {
            GL.ShaderSource(shader, source);
            GL.CompileShader(shader);
            GL.GetShader(shader, ShaderParameter.CompileStatus, out int compiled);
            if (compiled == 0)
                throw new InvalidOperationException($"{stage} compilation failed: {GL.GetShaderInfoLog(shader)}");

            GL.AttachShader(_handle, shader);
            return shader;
        }
        finally
        {
            // Attached shaders remain alive until detached or the program is deleted.
            GL.DeleteShader(shader);
        }
    }

    /// <summary>Bind the program for drawing on the window thread.</summary>
    public void Use()
    {
        ObjectDisposedException.ThrowIf(_handle == 0, this);
        _window.RequireGraphicsContext();
        GL.UseProgram(_handle);
    }

    /// <summary>Bind the program and set one active scalar float uniform by its exact GLSL name.</summary>
    public void SetFloat(string name, float value)
    {
        ObjectDisposedException.ThrowIf(_handle == 0, this);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (!_floats.TryGetValue(name, out int location))
            throw new ArgumentException($"No active scalar float uniform named '{name}'.", nameof(name));
        Use();
        GL.Uniform1(location, value);
    }

    /// <summary>Bind the program and set one active vec3 uniform by its exact GLSL name.</summary>
    public void SetVector3(string name, Vector3 value)
    {
        ObjectDisposedException.ThrowIf(_handle == 0, this);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (!_vectors.TryGetValue(name, out int location))
            throw new ArgumentException($"No active vec3 uniform named '{name}'.", nameof(name));
        Use();
        GL.Uniform3(location, value.X, value.Y, value.Z);
    }

    /// <summary>
    /// Bind a material. Shaders use vec4 baseColor and optionally the pair
    /// sampler2D baseTexture and float useBaseTexture. Unit zero is reserved for the color map.
    /// </summary>
    public void SetMaterial(Material material)
    {
        ObjectDisposedException.ThrowIf(_handle == 0, this);
        ArgumentNullException.ThrowIfNull(material);

        bool hasMap = _samplers.TryGetValue("baseTexture", out int sampler);
        bool hasSwitch = _floats.TryGetValue("useBaseTexture", out int enabled);
        if (_baseColor < 0 || _invalidMaterial || hasMap != hasSwitch)
            throw new InvalidOperationException("Expected vec4 baseColor and either both or neither of sampler2D baseTexture and float useBaseTexture.");
        if (!hasMap && material.BaseTexture != null)
            throw new InvalidOperationException("This shader only accepts solid materials.");

        // Check the context and resource lifetime before changing any program state.
        _window.RequireGraphicsContext();
        material.BaseTexture?.Bind(_window, 0);
        GL.UseProgram(_handle);
        var rgba = material.BaseColor;
        GL.Uniform4(_baseColor, rgba.X, rgba.Y, rgba.Z, rgba.W);
        if (hasMap)
        {
            GL.Uniform1(sampler, 0);
            GL.Uniform1(enabled, material.BaseTexture == null ? 0f : 1f);
        }
    }

    /// <summary>Replace all lights. Supply linear RGB ambient, an optional sun and up to four point lights.</summary>
    public void SetLights(Vector3 ambient, DirectionalLight sun = default, ReadOnlySpan<PointLight> points = default)
    {
        ObjectDisposedException.ThrowIf(_handle == 0, this);
        if (!Lighting.Finite(ambient) || ambient.X < 0 || ambient.Y < 0 || ambient.Z < 0)
            throw new ArgumentOutOfRangeException(nameof(ambient));
        if (points.Length > Lighting.MaxPointLights)
            throw new ArgumentOutOfRangeException(nameof(points));
        foreach (var point in points)
            if (point.Range <= 0)
                throw new ArgumentException("Point lights must have a positive range.", nameof(points));

        _window.RequireGraphicsContext();
        _lights ??= new LightUniforms(_handle);
        GL.UseProgram(_handle);
        _lights.Upload(ambient, sun, points);
    }

    /// <summary>Bind the light positions and matching depth layers from the last successful shadow pass.</summary>
    public void SetShadowedLights(Vector3 ambient, ShadowMap shadows)
    {
        ObjectDisposedException.ThrowIf(_handle == 0, this);
        ArgumentNullException.ThrowIfNull(shadows);
        if (!Lighting.Finite(ambient) || ambient.X < 0 || ambient.Y < 0 || ambient.Z < 0)
            throw new ArgumentOutOfRangeException(nameof(ambient));
        _window.RequireGraphicsContext();
        shadows.Validate(_window);
        _lights ??= new LightUniforms(_handle);
        if (!_lights.SupportsShadows)
            throw new InvalidOperationException("Include ShadowMap.FragmentSource before Lighting.FragmentSource.");
        GL.UseProgram(_handle);
        _lights.Upload(ambient, shadows.Sun, shadows.Points, shadows);
    }

    /// <summary>Send a System.Numerics row-vector transform to a GLSL mat4 for matrix * column vector.</summary>
    public void SetMatrix4(string name, in Matrix4x4 value)
    {
        ObjectDisposedException.ThrowIf(_handle == 0, this);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (!_matrices.TryGetValue(name, out int location))
            throw new ArgumentException($"No active mat4 uniform named '{name}'.", nameof(name));

        Use();
        UploadMatrix(location, value);
    }

    internal static void UploadMatrix(int location, in Matrix4x4 value)
    {
        // GL reads the rows as columns, transposing the transform exactly once.
        var matrix = new OpenTK.Mathematics.Matrix4(
            value.M11, value.M12, value.M13, value.M14,
            value.M21, value.M22, value.M23, value.M24,
            value.M31, value.M32, value.M33, value.M34,
            value.M41, value.M42, value.M43, value.M44);
        GL.UniformMatrix4(location, false, ref matrix);
    }

    /// <summary>Bind the program and leave the texture bound to the selected sampler unit.</summary>
    public void SetTexture(string name, Texture2D texture, int unit = 0)
    {
        ObjectDisposedException.ThrowIf(_handle == 0, this);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(texture);
        if ((uint)unit >= (uint)_unitCount)
            throw new ArgumentOutOfRangeException(nameof(unit));
        if (!_samplers.TryGetValue(name, out int location))
            throw new ArgumentException($"No active sampler2D uniform named '{name}'.", nameof(name));

        _window.RequireGraphicsContext();
        texture.Bind(_window, unit);
        GL.UseProgram(_handle);
        GL.Uniform1(location, unit);
    }

    /// <summary>Release the program on the window thread before the context is destroyed.</summary>
    public void Dispose()
    {
        if (_handle == 0)
            return;

        _window.RequireGraphicsContext();
        if (GL.GetInteger(GetPName.CurrentProgram) == _handle)
            GL.UseProgram(0);
        GL.DeleteProgram(_handle);
        _handle = 0;
    }
}
