using Divine.Engine.Rendering;

namespace Divine.Engine.Desktop.Rendering;

/// <summary>One cached sunlight lookup and a single-scattering shader for a planet-centered scene.</summary>
public sealed class AtmosphereMap : IDisposable
{
    private readonly Texture2D _sunlight;
    public PlanetAtmosphere Profile { get; }

    internal AtmosphereMap(WindowApplication window, PlanetAtmosphere profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        window.RequireGraphicsContext();
        Profile = profile;
        const int width = 256, height = 96;
        var pixels = new byte[width * height * 4];
        for (int y = 0; y < height; y++)
        {
            float v = (float)y / (height - 1);
            float altitude = v * v * profile.Thickness;
            for (int x = 0; x < width; x++)
            {
                float cosine = 2f * x / (width - 1) - 1;
                var light = profile.SunTransmittance(altitude, cosine);
                int i = 4 * (y * width + x);
                pixels[i] = (byte)MathF.Round(light.X * 255);
                pixels[i + 1] = (byte)MathF.Round(light.Y * 255);
                pixels[i + 2] = (byte)MathF.Round(light.Z * 255);
                pixels[i + 3] = 255;
            }
        }
        _sunlight = window.CreateTexture2D(width, height, pixels);
    }

    /// <summary>Bind the profile and lookup to a program that calls divineAtmosphere.</summary>
    public void Bind(ShaderProgram program, int textureUnit = 2)
    {
        ArgumentNullException.ThrowIfNull(program);
        program.SetTexture("divineSunlightMap", _sunlight, textureUnit);
        program.SetFloat("divinePlanetRadius", Profile.Radius);
        program.SetFloat("divineAirThickness", Profile.Thickness);
        program.SetVector3("divineRayleigh", Profile.Rayleigh);
        program.SetFloat("divineMie", Profile.Mie);
        program.SetFloat("divineMolecularHeight", Profile.RayleighScaleHeight);
        program.SetFloat("divineAerosolHeight", Profile.MieScaleHeight);
        program.SetFloat("divineAnisotropy", Profile.Anisotropy);
    }

    public void Dispose() => _sunlight.Dispose();

    /// <summary>Include after the GLSL version directive. Distances use the profile's units and colors are linear.</summary>
    public const string FragmentSource = """
        uniform sampler2D divineSunlightMap;
        uniform vec3 divineRayleigh;
        uniform float divinePlanetRadius, divineAirThickness, divineMie;
        uniform float divineMolecularHeight, divineAerosolHeight, divineAnisotropy;

        vec3 divineSunTransmittance(vec3 point, vec3 toSun) {
            float r = length(point);
            float cosine = r > 0.0 ? dot(point, toSun) / r : 0.0;
            float altitude = clamp((r - divinePlanetRadius) / divineAirThickness, 0.0, 1.0);
            vec2 uv = vec2(0.5 + 0.5 * cosine, sqrt(altitude));
            vec2 size = vec2(textureSize(divineSunlightMap, 0));
            return textureLod(divineSunlightMap, (uv * (size - 1.0) + 0.5) / size, 0.0).rgb;
        }

        // Supply unit directions and end the ray at the first opaque surface or the sky's far plane.
        vec3 divineAtmosphere(vec3 eye, vec3 ray, float limit, vec3 toSun, vec3 sunlight, vec3 background) {
            float outer = divinePlanetRadius + divineAirThickness;
            float closest = -dot(eye, ray);
            vec3 offset = eye + ray * closest;
            float discriminant = outer * outer - dot(offset, offset);
            if (discriminant <= 0.0) return background;
            float halfChord = sqrt(discriminant);
            float start = max(0.0, closest - halfChord);
            float finish = min(limit, closest + halfChord);
            if (finish <= start) return background;

            float mu = clamp(dot(ray, toSun), -1.0, 1.0);
            float g = divineAnisotropy;
            float rayleighPhase = 0.0596831 * (1.0 + mu * mu);
            float miePhase = 0.0795775 * (1.0 - g * g) /
                pow(max(1.0 + g * g - 2.0 * g * mu, 0.00001), 1.5);
            const int steps = 16;
            float ds = (finish - start) / float(steps);
            vec3 through = vec3(1);
            vec3 scattered = vec3(0);
            for (int i = 0; i < steps; i++) {
                vec3 p = eye + ray * (start + (float(i) + 0.5) * ds);
                float h = max(0.0, length(p) - divinePlanetRadius);
                vec3 molecular = divineRayleigh * exp(-h / divineMolecularHeight);
                float aerosol = divineMie * exp(-h / divineAerosolHeight);
                vec3 halfStep = exp(-0.5 * ds * (molecular + aerosol));
                vec3 source = molecular * rayleighPhase + aerosol * miePhase;
                scattered += through * halfStep * divineSunTransmittance(p, toSun) * source * ds;
                through *= halfStep * halfStep;
            }
            return through * background + scattered * sunlight;
        }
        """;
}
