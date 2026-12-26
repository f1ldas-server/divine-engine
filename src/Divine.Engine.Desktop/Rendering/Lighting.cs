using System.Numerics;
using OpenTK.Graphics.OpenGL4;

namespace Divine.Engine.Desktop.Rendering;

/// <summary>Parallel rays traveling in Direction. The default value turns this light off.</summary>
public readonly struct DirectionalLight
{
    public Vector3 Direction { get; }
    public Vector3 Radiance { get; }

    public DirectionalLight(Vector3 direction, Vector3 color, float intensity = 1)
    {
        float length = direction.Length();
        if (!float.IsFinite(length) || length <= 0)
            throw new ArgumentOutOfRangeException(nameof(direction));
        Direction = direction / length;
        Radiance = Lighting.Radiance(color, intensity);
    }
}

/// <summary>A local light whose diffuse contribution falls to zero at Range.</summary>
public readonly struct PointLight
{
    public Vector3 Position { get; }
    public Vector3 Radiance { get; }
    public float Range { get; }

    public PointLight(Vector3 position, Vector3 color, float range, float intensity = 1)
    {
        if (!Lighting.Finite(position))
            throw new ArgumentOutOfRangeException(nameof(position));
        if (!(range > 0) || !float.IsFinite(range))
            throw new ArgumentOutOfRangeException(nameof(range));
        Position = position;
        Range = range;
        Radiance = Lighting.Radiance(color, intensity);
    }
}

/// <summary>Shared world-space diffuse lighting for GLSL 330 fragment shaders.</summary>
public static class Lighting
{
    public const int MaxPointLights = 4;

    internal static bool Finite(Vector3 v) =>
        float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);

    internal static Vector3 Radiance(Vector3 color, float intensity)
    {
        if (!Finite(color) || color.X < 0 || color.Y < 0 || color.Z < 0)
            throw new ArgumentOutOfRangeException(nameof(color));
        if (intensity < 0 || !Finite(color * intensity))
            throw new ArgumentOutOfRangeException(nameof(intensity));
        return color * intensity;
    }

    /// <summary>Insert after the version directive. divineLight returns a linear RGB multiplier.</summary>
    public static string FragmentSource { get; } = $$"""
        uniform vec3 divineAmbient;
        uniform vec3 divineSunDirection;
        uniform vec3 divineSunColor;
        uniform int divinePointCount;
        uniform vec4 divinePointPositionRange[{{MaxPointLights}}];
        uniform vec3 divinePointColor[{{MaxPointLights}}];

        vec3 divineLight(vec3 position, vec3 normal)
        {
            float n2 = dot(normal, normal);
            if (n2 == 0.0)
                return divineAmbient;
            vec3 n = normal * inversesqrt(n2);
            float direct = max(dot(n, -divineSunDirection), 0.0);
            #ifdef DIVINE_SHADOWS
            if (direct > 0.0 && divineShadowsEnabled != 0)
                direct *= divineVisibility(0, position, n);
            #endif
            vec3 result = divineAmbient + divineSunColor * direct;
            for (int i = 0; i < divinePointCount; ++i)
            {
                vec4 light = divinePointPositionRange[i];
                vec3 delta = light.xyz - position;
                float distanceToLight = length(delta);
                if (distanceToLight == 0.0 || distanceToLight >= light.w)
                    continue;
                float cosine = max(dot(n, delta / distanceToLight), 0.0);
                float t = distanceToLight / light.w;
                float fade = 1.0 - t * t;
                float attenuation = fade * fade / (1.0 + dot(delta, delta));
                #ifdef DIVINE_SHADOWS
                if (cosine > 0.0 && divineShadowsEnabled != 0)
                    cosine *= divineVisibility(1 + i * 6 + divineFace(-delta), position, n);
                #endif
                result += divinePointColor[i] * cosine * attenuation;
            }
            return result;
        }
        """;
}

// Resolve only for programs that opt in. Never assume consecutive array locations.
internal sealed class LightUniforms
{
    private readonly int _ambient, _direction, _sun, _count;
    private readonly int[] _positions = new int[Lighting.MaxPointLights];
    private readonly int[] _colors = new int[Lighting.MaxPointLights];

    private readonly int _depth, _enabled;
    private readonly int[] _transforms = [];
    public bool SupportsShadows => _transforms.Length != 0;

    public LightUniforms(int program)
    {
        GL.GetProgram(program, GetProgramParameterName.ActiveUniforms, out int count);
        var uniforms = new Dictionary<string, (ActiveUniformType Type, int Size)>(StringComparer.Ordinal);
        for (int i = 0; i < count; i++)
        {
            string name = GL.GetActiveUniform(program, i, out int size, out var type);
            uniforms[name] = (type, size);
        }

        int Require(string name, ActiveUniformType type, int size = 1)
        {
            int location = GL.GetUniformLocation(program, name);
            if (location < 0 || !uniforms.TryGetValue(name, out var active) || active != (type, size))
                throw new InvalidOperationException($"Missing or incompatible lighting uniform '{name}'. Include Lighting.FragmentSource and call divineLight.");
            return location;
        }

        if (uniforms.ContainsKey("divineShadowDepth"))
        {
            _depth = Require("divineShadowDepth", ActiveUniformType.Sampler2DArrayShadow);
            _enabled = Require("divineShadowsEnabled", ActiveUniformType.Int);
            _transforms = new int[ShadowMap.MaxLayers];
            _transforms[0] = Require("divineShadowVP[0]", ActiveUniformType.FloatMat4, ShadowMap.MaxLayers);
            for (int i = 1; i < _transforms.Length; i++)
            {
                _transforms[i] = GL.GetUniformLocation(program, $"divineShadowVP[{i}]");
                if (_transforms[i] < 0)
                    throw new InvalidOperationException($"Missing shadow matrix {i}.");
            }
        }

        _ambient = Require("divineAmbient", ActiveUniformType.FloatVec3);
        _direction = Require("divineSunDirection", ActiveUniformType.FloatVec3);
        _sun = Require("divineSunColor", ActiveUniformType.FloatVec3);
        _count = Require("divinePointCount", ActiveUniformType.Int);
        _positions[0] = Require("divinePointPositionRange[0]", ActiveUniformType.FloatVec4, Lighting.MaxPointLights);
        _colors[0] = Require("divinePointColor[0]", ActiveUniformType.FloatVec3, Lighting.MaxPointLights);
        for (int i = 1; i < Lighting.MaxPointLights; i++)
        {
            _positions[i] = GL.GetUniformLocation(program, $"divinePointPositionRange[{i}]");
            _colors[i] = GL.GetUniformLocation(program, $"divinePointColor[{i}]");
            if (_positions[i] < 0 || _colors[i] < 0)
                throw new InvalidOperationException($"Missing lighting array element {i}.");
        }
    }

    public void Upload(Vector3 ambient, DirectionalLight sun, ReadOnlySpan<PointLight> points, ShadowMap? shadows = null)
    {
        static void Set(int location, Vector3 value) => GL.Uniform3(location, value.X, value.Y, value.Z);
        if (SupportsShadows)
        {
            GL.Uniform1(_depth, ShadowMap.Unit);
            GL.Uniform1(_enabled, shadows == null ? 0 : 1);
            if (shadows != null)
            {
                shadows.Bind();
                var transforms = shadows.Transforms;
                for (int i = 0; i < transforms.Length; i++)
                    ShaderProgram.UploadMatrix(_transforms[i], transforms[i]);
            }
        }
        Set(_ambient, ambient);
        Set(_direction, sun.Direction);
        Set(_sun, sun.Radiance);
        GL.Uniform1(_count, points.Length);
        for (int i = 0; i < points.Length; i++)
        {
            var p = points[i];
            GL.Uniform4(_positions[i], p.Position.X, p.Position.Y, p.Position.Z, p.Range);
            Set(_colors[i], p.Radiance);
        }
    }
}
