namespace Divine.Engine.Desktop.Rendering;

/// <summary>GLSL 330 helpers for a radial or planar ocean. Supply world positions in meters and time in seconds.</summary>
public static class OceanShader
{
    /// <summary>Conservative length bound for the sum of the four wave offsets.</summary>
    public const float MaxDisplacement = 0.20f;

    /// <summary>Four deep-water waves. Use the same undisplaced point and unit up on both sides of a patch edge.</summary>
    public const string VertexSource = """
        void divineWave(vec3 p, vec3 up, float t, vec3 direction, float k, float amplitude,
                        inout vec3 offset, inout vec3 slope) {
            vec3 d = normalize(direction);
            vec3 tangent = d - up * dot(d, up);
            float phase = k * dot(d, p) - sqrt(9.81 * k) * t;
            vec3 horizontal = amplitude * cos(phase) * tangent;
            offset += amplitude * sin(phase) * up + 0.48 * horizontal;
            slope += k * horizontal;
        }
        vec3 divineOcean(vec3 p, vec3 up, float t, out vec3 normal) {
            vec3 offset = vec3(0), slope = vec3(0);
            divineWave(p, up, t, vec3(1,0.2,0.6), 0.60, 0.095, offset, slope);
            divineWave(p, up, t, vec3(-0.2,0.3,1), 1.05, 0.055, offset, slope);
            divineWave(p, up, t, vec3(0.7,-0.6,1), 2.05, 0.032, offset, slope);
            divineWave(p, up, t, vec3(-1,0.4,0.3), 3.40, 0.015, offset, slope);
            normal = normalize(up - slope);
            return p + offset;
        }
        """;

    /// <summary>Linear RGB. View and sun point away from the surface. Pass incident lighting and reflected sky.</summary>
    public const string FragmentSource = """
        vec3 divineRipples(vec3 p, vec3 n, float t) {
            vec3 phase = vec3(dot(p,vec3(7,3,14)),dot(p,vec3(-12,10,5)),dot(p,vec3(22,-6,19)));
            phase -= t * vec3(12,13,17);
            vec3 bend = 1.8 * sin(0.31 * phase.yzx + sin(0.14 * phase.zxy));
            vec3 ripple = sin(phase + bend + 0.8 * sin(phase.yzx)) *
                          (1.0 - smoothstep(vec3(0.7), vec3(3), fwidth(phase)));
            ripple += 0.52 * sin(phase.zxy * 2.45 + bend * 2.0) *
                      (1.0 - smoothstep(vec3(0.5), vec3(2), fwidth(phase.zxy) * 2.45));
            return normalize(n + 0.042 * (ripple - dot(n, ripple) * n));
        }
        vec3 divineWater(vec3 n, vec3 view, vec3 sun, vec3 light, vec3 sky, float depth, float foam) {
            float facing = clamp(dot(n, view), 0.0, 1.0);
            float fresnel = 0.02 + 0.98 * pow(1.0 - facing, 5.0);
            float glint = max(0.0, dot(reflect(-view, n), sun));
            vec3 shallow = vec3(0.025, 0.54, 0.48);
            vec3 deep = vec3(0.002, 0.044, 0.115);
            vec3 water = mix(deep, shallow, exp(-1.85 * max(0.0, depth)));
            vec3 reflection = sky + light * (24.0 * pow(glint, 340.0) + 1.6 * pow(glint, 34.0));
            return mix(mix(water * light, reflection, fresnel), light * vec3(0.76, 0.94, 1), clamp(foam, 0.0, 1.0));
        }
        """;
}
