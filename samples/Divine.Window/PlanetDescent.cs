using System.Numerics;
using Divine.Engine.Desktop;
using Divine.Engine.Desktop.Rendering;

// A local terrain patch replaces the orbit mesh once the globe fills the window.
internal sealed class PlanetDescent(WindowApplication window)
{
    public const int Steps = 31;

    private const string VertexSource = """
        #version 330 core
        layout(location = 0) in vec3 position;
        uniform mat4 basis;
        uniform float travel;
        uniform float aspect;
        uniform float backdrop;
        out vec3 offset;
        out vec3 slopeNormal;
        flat out vec3 eye;
        flat out float ground;
        """ + "\n" + LodDemo.NoiseSource + "\n" + """
        float elevation(vec3 direction)
        {
            vec3 p = mat3(basis) * normalize(direction);
            float h = terrain(p * 3.6);
            float ridge = 1.0 - abs(terrain(p * 28.0) * 2.0 - 1.0);
            float hills = ridge * ridge * 0.007 + terrain(p * 120.0) * 0.0014;
            return smoothstep(0.0, 5.0, travel) * max(0.0, (h - 0.56) * 0.11 + hills);
        }

        void main()
        {
            ground = 1.0 + elevation(vec3(0, 0, 1));
            float altitude = 0.4858 * exp(-0.34 * min(travel, 21.0));
            float depth = 0.001 * (exp(0.66 * max(0.0, travel - 21.0)) - 1.0);
            eye = vec3(0, 0, ground + altitude - depth);

            // Pitch toward the local horizon during the approach, then look down into the cutaway.
            float tilt = 1.52 * smoothstep(0.0, 16.0, travel) * (1.0 - smoothstep(18.0, 21.0, travel));
            float c = cos(tilt), s = sin(tilt);
            float lens = 1.0 / tan(radians(24.0));
            if (backdrop > 0.5)
            {
                vec2 uv = position.xy * vec2(aspect, 1.0) / lens;
                offset = vec3(uv.x, uv.y*c + s, uv.y*s - c);
                gl_Position = vec4(position.xy, 0.999999, 1.0);
                return;
            }

            // Concentrate vertices underneath the camera while retaining a curved horizon.
            vec2 grid = position.xy;
            vec3 dir = normalize(vec3(grid * (0.017 + 0.68 * dot(grid, grid)), 1.0));
            offset = dir * (1.0 + elevation(dir)) - eye;
            float e = 0.00055 + length(grid) * 0.007;
            vec3 dx = vec3(e,0,0), dy = vec3(0,e,0);
            float gx = elevation(dir + dx) - elevation(dir - dx);
            float gy = elevation(dir + dy) - elevation(dir - dy);
            slopeNormal = dir - vec3(gx,gy,0) / (2.0 * e);
            float forward = offset.y * s - offset.z * c;
            float up = offset.y * c + offset.z * s;
            gl_Position = vec4(offset.x * lens / aspect, up * lens, forward - 0.00002, forward);
        }
        """;

    private const string FragmentSource = """
        #version 330 core
        uniform mat4 basis;
        uniform float travel;
        uniform float backdrop;
        in vec3 offset;
        in vec3 slopeNormal;
        flat in vec3 eye;
        flat in float ground;
        out vec4 color;
        """ + "\n" + LodDemo.NoiseSource + "\n" + """
        // Intersect an open, widening shaft and the core sphere in planet-radius units.
        vec3 interior(vec3 ray)
        {
            float spread = 0.21;
            float slope = length(ray.xy) + spread * ray.z;
            float wall = (0.00055 + (ground - eye.z) * spread) / max(slope, 0.00001);
            float disc = 0.19 * 0.19 - eye.z * eye.z * dot(ray.xy, ray.xy);
            float core = -eye.z * ray.z - sqrt(max(disc, 0.0));
            if (disc >= 0.0 && core < wall)
            {
                vec3 n = normalize(eye + ray * core);
                float cells = terrain(n * 8.0);
                return vec3(1.0, 0.47, 0.09) + vec3(0.35, 0.68, 0.67) * cells
                    + vec3(0.3, 0.22, 0.05) * pow(1.0 - abs(dot(n,-ray)), 2.0);
            }

            vec3 hit = eye + ray * wall;
            float depth = max(ground - hit.z, 0.0);
            vec3 ring = vec3(normalize(hit.xy) * 4.0, log(1.0 + 500.0 * depth) * 3.0);
            float grit = terrain(ring);
            float band = sin(ring.z * 6.0 + grit * 9.0);
            float heat = smoothstep(0.02, 0.45, depth);
            float fissure = smoothstep(0.80, 1.0, band) * smoothstep(0.38, 0.62, grit);
            vec3 rock = mix(vec3(0.42, 0.26, 0.18), vec3(0.76, 0.12, 0.025), heat);
            float glow = smoothstep(0.6, 0.86, depth);
            return rock * (0.32 + grit + 0.22 * band) + vec3(1, 0.36, 0.04) *
                (fissure * (0.17 + heat) + glow + 0.35 * heat);
        }

        void main()
        {
            vec3 ray = normalize(offset);
            if (travel >= 21.0 || (travel > 20.0 && length(offset.xy) < 0.00055 * smoothstep(20.0, 21.0, travel)))
            {
                color = vec4(interior(ray), 1.0);
                return;
            }

            vec3 sun = normalize(vec3(-0.74, 0.58, 0.48));
            float air = 1.0 - smoothstep(1.025, 1.24, eye.z);
            vec3 haze = vec3(0.78, 0.88, 0.97);
            vec3 sky = mix(haze, vec3(0.085, 0.36, 0.77), smoothstep(-0.05, 0.48, ray.z));
            vec3 rgb = mix(vec3(10,18,32)/255.0, sky, air);
            float distanceToGround = length(offset);
            if (backdrop < 0.5)
            {
                vec3 hit = eye + offset;
                vec3 p = mat3(basis) * normalize(hit);
                float h = terrain(p * 3.6);
                float detail = smoothstep(0.0, 6.0, travel);
                float height = length(hit) - 1.0;
                float land = mix(smoothstep(0.524, 0.536, h), smoothstep(0.00008, 0.00065, height), detail);
                vec3 sea = mix(vec3(0.018, 0.11, 0.36), vec3(0.03, 0.82, 0.84), smoothstep(0.39, 0.54, h));
                vec3 rock = mix(vec3(0.25, 0.53, 0.28), vec3(0.83, 0.69, 0.46), smoothstep(0.56, 0.77, h));
                vec3 n = normalize(slopeNormal);
                float grain = 0.62 * terrain(p * 520.0) + 0.38 * terrain(p * 3300.0);
                float slope = 1.0 - abs(dot(n, normalize(hit)));
                vec3 grass = mix(vec3(0.032, 0.15, 0.075), vec3(0.64, 0.81, 0.34), smoothstep(0.19, 0.81, grain));
                vec3 stone = vec3(0.44, 0.41, 0.37) * (0.33 + 1.15 * grain);
                rock = mix(rock, mix(grass, stone, smoothstep(0.025, 0.19, slope)), detail);
                vec3 surface = mix(sea, rock, land);
                surface = mix(surface, vec3(0.89, 0.97, 1), smoothstep(0.97, 1.06, abs(p.y) + 0.23 * h));
                float snow = smoothstep(0.016, 0.022, height + 0.004 * grain);
                surface = mix(surface, vec3(0.9, 0.95, 1.0), snow);
                float light = max(dot(n, sun), 0.0);
                float ripples = terrain(p * vec3(800.0, 3600.0, 800.0));
                float glint = pow(max(dot(reflect(-sun, n), -ray), 0.0), 46.0);
                float closeUp = 1.0 - smoothstep(0.02, 0.13, distanceToGround);
                float grazing = pow(1.0 - clamp(dot(n, -ray), 0.0, 1.0), 4.0);
                sea *= 0.82 + 0.32 * ripples;
                sea = mix(sea, sky, 0.75 * grazing);
                sea += vec3(0.9,0.98,1) * smoothstep(0.67, 0.83, ripples);
                surface = mix(surface, sea, (1.0 - land) * closeUp);
                vec3 lighting = mix(vec3(0.08 + 1.16 * sqrt(light)), vec3(0.21, 0.25, 0.33) + 1.09 * light, detail);
                rgb = surface * lighting;
                rgb += vec3(0.59, 0.88, 1) * (1.0 - land) * glint;
                rgb = mix(rgb, haze, air * (1.0 - exp(-distanceToGround * 10.0)));
            }

            // Intersect the cloud shell from above or below. Only draw it in front of the terrain.
            float shell = 1.0 + 0.061 * smoothstep(0.0, 4.0, travel);
            float b = dot(eye, ray);
            float disc = b*b + shell*shell - dot(eye,eye);
            float t = -b + (eye.z < shell ? 1.0 : -1.0) * sqrt(max(0.0, disc));
            if (disc >= 0.0 && t > 0.0 && (backdrop > 0.5 || t < distanceToGround + 0.0001))
            {
                vec3 q = mat3(basis) * normalize(eye + ray*t);
                float cloud = terrain(q * vec3(4,9,4) + 7.0);
                float opacity = smoothstep(0.53, 0.72, cloud);
                rgb = mix(rgb, vec3(0.96, 0.98, 1), opacity);
            }
            float mist = 1.0 - smoothstep(0.0, 0.012, abs(eye.z - 1.061));
            color = vec4(mix(rgb, haze, mist * 0.78), 1.0);
        }
        """;

    private ShaderProgram? _program;
    private Mesh? _sky, _patch;

    private Mesh CreateGrid(int resolution)
    {
        int side = resolution + 1;
        var vertices = new MeshVertex[side * side];
        var indices = new uint[resolution * resolution * 6];
        int index = 0;
        for (int y = 0; y < side; y++)
        for (int x = 0; x < side; x++)
        {
            int i = y * side + x;
            vertices[i] = new MeshVertex(new Vector3(2f*x/resolution - 1, 2f*y/resolution - 1, 0), Vector3.One);
            if (x == resolution || y == resolution)
                continue;
            uint a = (uint)i, b = a + 1, c = a + (uint)side, d = c + 1;
            indices[index++] = a;
            indices[index++] = b;
            indices[index++] = c;
            indices[index++] = b;
            indices[index++] = d;
            indices[index++] = c;
        }
        return window.CreateMesh(vertices, indices);
    }

    public void Draw(Vector3 direction, int width, int height, float travel)
    {
        _program ??= window.CreateShaderProgram(VertexSource, FragmentSource);
        _sky ??= CreateGrid(1);
        _patch ??= CreateGrid(256);
        _program.SetMatrix4("basis", Matrix4x4.CreateWorld(Vector3.Zero, -Vector3.Normalize(direction), Vector3.UnitY));
        _program.SetFloat("travel", travel);
        _program.SetFloat("aspect", (float)width / height);
        _program.SetFloat("backdrop", 1);
        _sky.Draw();
        if (travel < 21)
        {
            _program.SetFloat("backdrop", 0);
            _patch.Draw();
        }
        window.DrawCounts = window.InstanceCounts = window.TriangleCounts = null;
    }

    public void Shutdown()
    {
        _patch?.Dispose();
        _sky?.Dispose();
        _program?.Dispose();
    }
}
