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
    private static readonly LodSelector Finest = new([]);
    private static readonly Vector3 Day = Vector3.Normalize(new Vector3(-0.52f, 0.75f, 0.58f));
    private static readonly Vector3 Home = Radial(InitialYaw, InitialPitch);
    private static readonly Vector3 East = Vector3.Normalize(Day - Home * Vector3.Dot(Home, Day));
    private static readonly Vector3[] Suns = [Day, Vector3.Normalize(East - 0.342f * Home),
        Vector3.Normalize(0.31f * East - Home)];
    private static readonly string[] Times = ["DAY", "SUNSET", "NIGHT"];
    private readonly PerspectiveCamera _camera = new(44, 1, 850);
    private readonly List<TerrainTile> _tiles = [];
    private readonly ShadowCaster[] _casters = new ShadowCaster[6 * Patches * Patches];
    private int _seed = InitialSeed;
    private float _yaw = InitialYaw, _pitch = InitialPitch, _distance = InitialDistance;
    private bool _grid, _faces, _full, _smooth;
    private bool _air = true, _horizon;
    private float _altitude = 7;
    private int _time;
    private int _shadowTime = -1;
    public SphericalTerrain Terrain { get; private set; } = CreateTerrain(InitialSeed, Relief);
    public string SunName => Times[_time];
    public void CycleSun() => _time = (_time + 1) % Suns.Length;
    public void ResetSun() => _time = 0;
    private SampleCanvas? _canvas;
    private ShaderProgram? _program;
    private ShadowMap? _shadows;
    private AtmosphereMap? _atmosphere;
    private Mesh? _background;

    private static Vector3 Radial(float yaw, float pitch) =>
        new(MathF.Cos(pitch) * MathF.Sin(yaw), MathF.Sin(pitch), MathF.Cos(pitch) * MathF.Cos(yaw));

    public void Update(InputState input)
    {
        if (!input.IsFocused)
            return;
        var keys = input.Keyboard;
        if (keys.WasPressed(Key.A)) _air = !_air;
        if (keys.WasPressed(Key.H)) _horizon = !_horizon;
        if (keys.WasPressed(Key.T)) CycleSun();
        if (keys.WasPressed(Key.G)) _grid = !_grid;
        if (keys.WasPressed(Key.B)) _faces = !_faces;
        if (keys.WasPressed(Key.D)) _full = !_full;
        if (keys.WasPressed(Key.Space)) _smooth = !_smooth;
        if (keys.WasPressed(Key.Right)) _seed++;
        if (keys.WasPressed(Key.Left)) _seed--;
        var drag = input.Mouse.IsDown(MouseButton.Left) ? input.MouseDelta : Vector2.Zero;
        _yaw = MathF.IEEERemainder(_yaw - drag.X * 0.006f, MathF.Tau);
        _pitch = Math.Clamp(_pitch + drag.Y * 0.005f, -1.56f, 1.56f);
        if (_horizon)
            _altitude = Math.Clamp(_altitude - input.ScrollDelta.Y * 0.5f, 7, 13);
        else
            _distance = Math.Clamp(_distance - input.ScrollDelta.Y * 18, 126, 620);
        if (keys.WasPressed(Key.R))
        {
            _seed = InitialSeed;
            _yaw = InitialYaw;
            _pitch = InitialPitch;
            _distance = InitialDistance;
            _air = true;
            _horizon = false;
            _time = 0;
            _altitude = 7;
            _grid = _faces = _full = _smooth = false;
            foreach (var tile in _tiles)
                tile.Previous = -1;
        }
    }

    private static SphericalTerrain CreateTerrain(int seed, float heightScale) =>
        new(new TerrainNoise(seed, frequency: 0.042, octaves: 7, persistence: 0.56),
            Radius, heightScale, cellsPerPatch: 48, patchesPerSide: Patches);

    private void Build(LodSelector selector)
    {
        foreach (var tile in _tiles)
            tile.Dispose();
        _tiles.Clear();
        foreach (var face in Enum.GetValues<CubeFace>())
        for (int y = 0; y < Patches; y++)
        for (int x = 0; x < Patches; x++)
            _tiles.Add(new TerrainTile(window, Terrain.Generate(face, x, y), selector));
    }

    public void Draw(int width, int height) => DrawScene(width, height, 0, 0);

    public void DrawScene(int width, int height, float seaRadius, float seconds, PlanetView? flight = null)
    {
        _canvas ??= new SampleCanvas(window);
        _program ??= window.CreateShaderProgram(Vertex, Fragment);
        _shadows ??= window.CreateShadowMap(2048);
        _atmosphere ??= window.CreateAtmosphereMap(new PlanetAtmosphere(Radius, 14,
            new Vector3(0.028f, 0.067f, 0.16f), 0.032f, 2.45f, 1.05f));
        _background ??= window.CreateMesh(
        [
            new(new Vector3(-1, -1, 0), default), new(new Vector3(3, -1, 0), default),
            new(new Vector3(-1, 3, 0), default)
        ], [0, 1, 2]);
        float heightScale = _smooth ? 0 : Relief;
        var selector = flight.HasValue ? Finest : Selector;
        if (Terrain.Noise.Seed != _seed || Terrain.HeightScale != heightScale)
        {
            Terrain = CreateTerrain(_seed, heightScale);
            Build(selector);
        }
        else if (_tiles.Count == 0 || _tiles[0].Group.Count != selector.LevelCount)
            Build(selector);

        var camera = _camera;
        var radial = Radial(_yaw, _pitch);
        var eye = (_horizon ? Radius + _altitude : _distance) * radial;
        if (flight is PlanetView view)
        {
            eye = view.Position;
            float field = 44 + 12 / (1 + view.Clearance / 5);
            camera = new PerspectiveCamera(field, Math.Clamp(view.Clearance * 0.08f, 0.025f, 1), 850);
            camera.LookAt(eye, eye + view.Forward, view.Up);
        }
        else if (_horizon)
        {
            var north = Radial(_yaw, _pitch + MathF.PI / 2);
            var west = new Vector3(-MathF.Cos(_yaw), 0, MathF.Sin(_yaw));
            var forward = Vector3.Normalize(north + 1.6f * west) - 0.29f * radial;
            camera.LookAt(eye, eye + forward, radial);
        }
        else
            camera.LookAt(eye, Vector3.Zero, Vector3.UnitY);
        float aspect = (float)width / height;
        var vp = camera.GetViewProjection(aspect);
        bool dirty = _shadowTime != _time;
        for (int i = 0; i < _tiles.Count; i++)
            dirty |= _tiles[i].Select(vp, width, height, _full, ref _casters[i]);
        if (dirty)
        {
            var sun = new DirectionalLight(-Suns[_time], new Vector3(1, 0.86f, 0.70f), 1.7f);
            _shadows.Render(_casters, Vector3.Zero, Radius + Relief, sun);
            _shadowTime = _time;
        }

        _program.SetMatrix4("vp", vp);
        _program.SetVector3("eye", eye);
        _program.SetFloat("air", _air ? 1 : 0);
        _atmosphere.Bind(_program);
        _program.SetShadowedLights(new Vector3(0.054f, 0.085f, 0.15f), _shadows);
        _program.SetFloat("screenHeight", height);
        _program.SetFloat("aspect", aspect);
        _program.SetFloat("radius", Radius);
        _program.SetFloat("relief", heightScale);
        _program.SetFloat("grid", _grid ? 1 : 0);
        _program.SetFloat("sky", 0);
        _program.SetFloat("seconds", seconds);
        _program.SetFloat("flight", flight.HasValue ? 1 : 0);
        _program.SetFloat("sea", 0);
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
        if (seaRadius > 0)
        {
            _program.SetFloat("sea", seaRadius);
            // Allow radial reprojection plus wave displacement before culling ocean patches.
            var margin = new Vector3(heightScale + Math.Abs(seaRadius - Radius) + OceanShader.MaxDisplacement);
            foreach (var tile in _tiles)
            {
                var mesh = tile.Group[Math.Max(0, tile.VisibleLevel)];
                if (flight.HasValue && !new BoundingBox(mesh.Bounds.Min - margin, mesh.Bounds.Max + margin)
                    .IntersectsFrustum(vp))
                    continue;
                mesh.Draw();
                triangles += mesh.TriangleCount;
                full += tile.Group[0].TriangleCount;
            }
            _program.SetFloat("sea", 0);
        }
        // Draw the sky last so the planet occludes the expensive air pass on those pixels.
        _program.SetFloat("sky", 1);
        _background.Draw();
        window.TriangleCounts = (triangles, full);
        if (seaRadius > 0)
            return;

        const int white = 0xEBF4FF, muted = 0xA6BBD2, gold = 0xFFB756;
        _canvas.Stroke(new(40, 32), new(48, 32), gold, 22);
        _canvas.Text(66, 22, "SPHERICAL TERRAIN", white, 3);
        _canvas.Text(410, 25, _air ? "A AIR ON" : "A AIR OFF", _air ? 0x79D6FF : muted);
        _canvas.Text(570, 25, _horizon ? "H HORIZON" : "H ORBIT", white);
        _canvas.Text(730, 25, $"T {Times[_time]}", gold);
        _canvas.Text(887, 25, $"SEED {_seed}", muted);
        _canvas.Text(1020, 25, $"{(_full ? "FULL" : "AUTO")} {triangles} TRIS", white);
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
        _atmosphere?.Dispose();
        _program?.Dispose();
        _canvas?.Dispose();
    }

    private const string Vertex = "#version 330 core\n" + OceanShader.VertexSource + "\n" + """
        layout(location = 0) in vec3 position;
        layout(location = 2) in vec2 texCoord;
        layout(location = 3) in vec3 normal;
        uniform mat4 vp;
        uniform float sky;
        uniform float sea, seconds;
        out float depth;
        uniform vec3 eye;
        out vec3 world, n, sight;
        out vec2 uv;
        void main() {
            world = position;
            n = normal;
            uv = texCoord;
            depth = 0.0;
            if (sea > 0.0) {
                vec3 up = normalize(position);
                world = divineOcean(sea * up, up, seconds, n);
                depth = length(world) - length(position);
            }
            if (sky > 0.5) {
                gl_Position = vec4(position.xy, 0.99999, 1);
                vec4 farPoint = inverse(vp) * vec4(position.xy, 1, 1);
                sight = farPoint.xyz / farPoint.w - eye;
            } else {
                gl_Position = vp * vec4(world, 1);
                sight = world - eye;
            }
        }
        """;

    private static readonly string Fragment = "#version 330 core\n" + ShadowMap.FragmentSource + "\n"
        + Lighting.FragmentSource + "\n" + AtmosphereMap.FragmentSource + "\n" + OceanShader.FragmentSource + "\n" + """
        in float depth;
        uniform float sea, seconds, flight;
        in vec3 world, n, sight;
        in vec2 uv;
        uniform vec3 eye;
        uniform float screenHeight, aspect, radius, relief, grid, face, sky, air;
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
            vec3 ray = normalize(sight);
            vec3 sun = -divineSunDirection;
            vec3 power = vec3(9.0, 8.6, 8.1);
            if (sky > 0.5) {
                vec3 bg = mix(vec3(0.012, 0.022, 0.055), vec3(0.068, 0.135, 0.20),
                    exp(-3.5 * dot(screen, screen)));
                float daylight = smoothstep(-0.48, -0.30, dot(normalize(eye), sun));
                float inside = 1.0 - smoothstep(0.5, 1.0, (length(eye) - radius) / divineAirThickness);
                bg += stars(gl_FragCoord.xy) * (1.0 - air * daylight * inside);
                float across = length(ray - sun);
                float disc = 1.0 - smoothstep(0.012, 0.014, across);
                vec3 light = bg * bg + power * (5.0 * disc + 0.014 * exp(-across * 38.0));
                if (air > 0.5)
                    light = divineAtmosphere(eye, ray, 850.0, sun, power, light);
                color = vec4(sqrt(light), 1);
                return;
            }

            vec3 radial = normalize(world);
            vec3 normal = normalize(n);
            float detail = flight * (1.0 - smoothstep(3.0, 24.0, length(sight)));
            if (sea > 0.0) {
                normal = divineRipples(world, normal, seconds);
                if (detail > 0.0)
                    normal = normalize(mix(normal, divineRipples(world * 3.1, normal, seconds * 1.65), detail));
                vec3 light = divineLight(world, normal);
                vec3 skyLight = vec3(0.28, 0.58, 0.96) * light;
                float shore = (1.0 - smoothstep(0.0, 0.14, depth)) * 0.75;
                shore *= 1.0 - detail * 0.75 * grain(world * 16.0 + vec3(0.38,0,0.22) * seconds);
                vec3 water = divineWater(normal, -ray, sun, light, skyLight, depth, shore);
                if (air > 0.5)
                    water = divineAtmosphere(eye, ray, length(sight), sun, power, water);
                color = vec4(sqrt(water), 1);
                return;
            }
            float height = (length(world) - radius) / max(relief, 0.001);
            float slope = 1.0 - dot(normal, radial);
            float rock = grain(radial * 134.0) * 0.58 + grain(radial * 319.0) * 0.28
                       + grain(radial * 683.0) * 0.14;
            if (detail > 0.0) {
                float grit = grain(world * 18.0) * 0.65 + grain(world * 45.0) * 0.35;
                rock += (grit - 0.5) * detail;
                vec3 rough = vec3(grain(world * 12.0), grit, grain(world * 26.0)) - 0.5;
                normal = normalize(normal + 0.45 * detail * rough);
            }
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
            vec3 light = divineLight(world, normal);
            if (air > 0.5) {
                float day = smoothstep(-0.35, 0.2, dot(radial, sun));
                vec3 ambient = mix(vec3(0.008, 0.024, 0.098), divineAmbient, day);
                light = ambient + (light - divineAmbient) * divineSunTransmittance(world, sun);
            }
            vec3 lit = base * base * light;
            if (air > 0.5)
                lit = divineAtmosphere(eye, ray, length(sight), sun, power, lit);
            lit = sqrt(lit);
            vec2 edge = min(uv, 1.0 - uv) / max(fwidth(uv), vec2(0.00001));
            lit = mix(lit, vec3(1, 0.86, 0.55), grid * (1.0 - smoothstep(0.05, 1.45, min(edge.x, edge.y))));
            color = vec4(lit, 1);
        }
        """;
}
