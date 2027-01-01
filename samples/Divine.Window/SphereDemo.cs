using System.Numerics;
using Divine.Engine.Desktop;
using Divine.Engine.Desktop.Rendering;
using Divine.Engine.Input;
using Divine.Engine.Rendering;
using Divine.Engine.Terrain;

internal sealed class SphereDemo(WindowApplication window) : IDisposable
{
    private const int InitialSeed = 42, Patches = 4;
    private const float Radius = 100, Relief = 6, InitialYaw = 0.53f, InitialPitch = 0.22f, InitialDistance = 366;
    private static readonly LodSelector Selector = new([145, 80]);
    private readonly PerspectiveCamera _camera = new(44, 1, 850);
    private readonly List<TerrainTile> _tiles = [];
    private readonly ShadowCaster[] _casters = new ShadowCaster[6 * Patches * Patches];
    private int _seed = InitialSeed;
    private float _yaw = InitialYaw, _pitch = InitialPitch, _distance = InitialDistance;
    private bool _grid, _faces, _full, _smooth;
    private SphericalTerrain? _terrain;
    private SampleCanvas? _canvas;
    private ShaderProgram? _program;
    private ShadowMap? _shadows;
    private Mesh? _background;

    public void Update(InputState input)
    {
        if (!input.IsFocused)
            return;
        var keys = input.Keyboard;
        if (keys.WasPressed(Key.G)) _grid = !_grid;
        if (keys.WasPressed(Key.B)) _faces = !_faces;
        if (keys.WasPressed(Key.D)) _full = !_full;
        if (keys.WasPressed(Key.Space)) _smooth = !_smooth;
        if (keys.WasPressed(Key.Right)) _seed++;
        if (keys.WasPressed(Key.Left)) _seed--;
        var drag = input.Mouse.IsDown(MouseButton.Left) ? input.MouseDelta : Vector2.Zero;
        _yaw = MathF.IEEERemainder(_yaw - drag.X * 0.006f, MathF.Tau);
        _pitch = Math.Clamp(_pitch + drag.Y * 0.005f, -1.56f, 1.56f);
        _distance = Math.Clamp(_distance - input.ScrollDelta.Y * 18, 126, 620);
        if (keys.WasPressed(Key.R))
        {
            _seed = InitialSeed;
            _yaw = InitialYaw;
            _pitch = InitialPitch;
            _distance = InitialDistance;
            _grid = _faces = _full = _smooth = false;
            foreach (var tile in _tiles)
                tile.Previous = -1;
        }
    }

    private void Build(float heightScale)
    {
        foreach (var tile in _tiles)
            tile.Dispose();
        _tiles.Clear();
        var noise = new TerrainNoise(_seed, frequency: 0.042, octaves: 7, persistence: 0.56);
        _terrain = new SphericalTerrain(noise, Radius, heightScale, cellsPerPatch: 48, patchesPerSide: Patches);
        foreach (var face in Enum.GetValues<CubeFace>())
        for (int y = 0; y < Patches; y++)
        for (int x = 0; x < Patches; x++)
            _tiles.Add(new TerrainTile(window, _terrain.Generate(face, x, y), Selector));
    }

    public void Draw(int width, int height)
    {
        _canvas ??= new SampleCanvas(window);
        _program ??= window.CreateShaderProgram(Vertex, Fragment);
        _shadows ??= window.CreateShadowMap(2048);
        _background ??= window.CreateMesh(
        [
            new(new Vector3(-1, -1, 0), default), new(new Vector3(3, -1, 0), default),
            new(new Vector3(-1, 3, 0), default)
        ], [0, 1, 2]);
        float heightScale = _smooth ? 0 : Relief;
        if (_terrain?.Noise.Seed != _seed || _terrain.HeightScale != heightScale)
            Build(heightScale);

        float ring = MathF.Cos(_pitch);
        var eye = _distance * new Vector3(ring * MathF.Sin(_yaw), MathF.Sin(_pitch), ring * MathF.Cos(_yaw));
        _camera.LookAt(eye, Vector3.Zero, Vector3.UnitY);
        float aspect = (float)width / height;
        var vp = _camera.GetViewProjection(aspect);
        bool dirty = false;
        for (int i = 0; i < _tiles.Count; i++)
            dirty |= _tiles[i].Select(vp, width, height, _full, ref _casters[i]);
        if (dirty)
        {
            var sun = new DirectionalLight(new Vector3(0.52f, -0.75f, -0.58f), new Vector3(1, 0.86f, 0.70f), 1.7f);
            _shadows.Render(_casters, Vector3.Zero, Radius + Relief, sun);
        }

        _program.SetMatrix4("vp", vp);
        _program.SetShadowedLights(new Vector3(0.054f, 0.085f, 0.15f), _shadows);
        _program.SetFloat("screenHeight", height);
        _program.SetFloat("aspect", aspect);
        _program.SetFloat("radius", Radius);
        _program.SetFloat("relief", heightScale);
        _program.SetFloat("grid", _grid ? 1 : 0);
        _program.SetFloat("sky", 1);
        _background.Draw();
        _program.SetFloat("sky", 0);
        int triangles = 0, full = 0;
        foreach (var tile in _tiles)
        {
            if (tile.VisibleLevel < 0)
                continue;
            var mesh = tile.Group[tile.VisibleLevel];
            _program.SetFloat("face", _faces ? (int)tile.Face!.Value : -1);
            mesh.Draw();
            triangles += mesh.TriangleCount;
            full += tile.Group[0].TriangleCount;
        }
        window.TriangleCounts = (triangles, full);

        const int white = 0xEBF4FF, muted = 0xA6BBD2, gold = 0xFFB756;
        _canvas.Stroke(new(40, 32), new(48, 32), gold, 22);
        _canvas.Text(66, 22, "SPHERICAL TERRAIN", white, 3);
        _canvas.Text(424, 25, $"SEED {_seed}", gold);
        _canvas.Text(670, 25, $"{_tiles.Count} PATCHES", muted);
        _canvas.Text(883, 25, _full ? "FULL" : "AUTO", white);
        _canvas.Text(1010, 25, $"{triangles} TRIANGLES", white);
        _canvas.Text(40, 683, "DRAG ORBIT", muted);
        _canvas.Text(191, 683, "WHEEL ZOOM", muted);
        _canvas.Text(342, 683, "ARROWS SEED", muted);
        _canvas.Text(505, 683, "SPACE SMOOTH", _smooth ? gold : white);
        _canvas.Text(680, 683, "B FACES", _faces ? gold : white);
        _canvas.Text(795, 683, "G GRID", _grid ? gold : white);
        _canvas.Text(898, 683, "D FULL", _full ? gold : white);
        _canvas.Text(1001, 683, "R RESET", muted);
        _canvas.Text(1120, 683, "F7 EXIT", muted);
        _canvas.Flush(width, height);
    }

    public void Dispose()
    {
        foreach (var tile in _tiles)
            tile.Dispose();
        _background?.Dispose();
        _shadows?.Dispose();
        _program?.Dispose();
        _canvas?.Dispose();
    }

    private const string Vertex = """
        #version 330 core
        layout(location = 0) in vec3 position;
        layout(location = 2) in vec2 texCoord;
        layout(location = 3) in vec3 normal;
        uniform mat4 vp;
        uniform float sky;
        out vec3 world, n;
        out vec2 uv;
        void main() {
            world = position;
            n = normal;
            uv = texCoord;
            gl_Position = sky > 0.5 ? vec4(position.xy, 0.99999, 1) : vp * vec4(position, 1);
        }
        """;

    private static readonly string Fragment = "#version 330 core\n" + ShadowMap.FragmentSource + "\n" + Lighting.FragmentSource + "\n" + """
        in vec3 world, n;
        in vec2 uv;
        uniform float screenHeight, aspect, radius, relief, grid, face, sky;
        out vec4 color;

        float hash(vec3 p) {
            p = fract(p * 0.1031);
            p += dot(p, p.yzx + 33.33);
            return fract((p.x + p.y) * p.z);
        }

        float grain(vec3 p) {
            vec3 cell = floor(p);
            vec3 f = smoothstep(0.0, 1.0, fract(p));
            vec3 d = vec3(1, 0, 0);
            return mix(
                mix(mix(hash(cell), hash(cell+d.xyy), f.x),
                    mix(hash(cell+d.yxy), hash(cell+d.xxy), f.x), f.y),
                mix(mix(hash(cell+d.yyx), hash(cell+d.xyx), f.x),
                    mix(hash(cell+d.yxx), hash(cell+d.xxx), f.x), f.y), f.z);
        }

        vec3 stars(vec2 p) {
            vec2 tile = floor(p / 21.0);
            float s = hash(vec3(tile, 1));
            vec2 center = 0.1 + 0.8 * vec2(hash(vec3(tile, 2)), hash(vec3(tile, 3)));
            float dist = length(fract(p / 21.0) - center) * 21.0;
            float light = pow(s, 7.0) * (1.0 - smoothstep(0.0, 1.55, dist));
            return light * mix(vec3(0.55, 0.8, 1), vec3(1, 0.82, 0.6), hash(vec3(tile, 4)));
        }

        void main() {
            vec2 screen = gl_FragCoord.xy / screenHeight - 0.5 * vec2(aspect, 1);
            if (abs(screen.y) > 0.412 * min(1.0, aspect * 0.5625))
                discard;
            if (sky > 0.5) {
                vec3 bg = mix(vec3(0.012, 0.022, 0.055), vec3(0.068, 0.135, 0.20),
                    exp(-3.5 * dot(screen, screen)));
                color = vec4(bg + stars(gl_FragCoord.xy), 1);
                return;
            }

            vec3 radial = normalize(world);
            vec3 normal = normalize(n);
            float height = (length(world) - radius) / max(relief, 0.001);
            float slope = 1.0 - dot(normal, radial);
            float rock = grain(radial * 134.0) * 0.58 + grain(radial * 319.0) * 0.28
                       + grain(radial * 683.0) * 0.14;
            float h = height + (rock - 0.5) * 0.19;
            vec3 base = mix(vec3(0.085, 0.125, 0.175), vec3(0.58, 0.245, 0.11), smoothstep(-0.45, -0.13, h));
            base = mix(base, vec3(0.88, 0.49, 0.22), smoothstep(-0.12, 0.08, h));
            base = mix(base, vec3(0.98, 0.79, 0.55), smoothstep(0.12, 0.38, h));
            base = mix(base, vec3(0.32, 0.22, 0.19), smoothstep(0.04, 0.29, slope));
            base = mix(base, vec3(0.92, 0.95, 1), smoothstep(0.40, 0.54, h - slope + pow(abs(radial.y), 8.0) * 0.85));
            base *= 0.74 + 0.52 * rock;
            if (relief == 0.0)
                base = vec3(0.56, 0.66, 0.78);
            if (face >= 0.0) {
                const vec3 palette[6] = vec3[6](vec3(0.98, 0.45, 0.19), vec3(0.77, 0.38, 0.87),
                    vec3(0.54, 0.72, 1), vec3(0.98, 0.78, 0.33), vec3(0.21, 0.85, 0.72), vec3(0.86, 0.33, 0.41));
                base = palette[int(face)];
            }
            vec3 lit = base * sqrt(divineLight(world, normal));
            vec2 edge = min(uv, 1.0 - uv) / max(fwidth(uv), vec2(0.00001));
            lit = mix(lit, vec3(1, 0.86, 0.55), grid * (1.0 - smoothstep(0.05, 1.45, min(edge.x, edge.y))));
            color = vec4(lit, 1);
        }
        """;
}
