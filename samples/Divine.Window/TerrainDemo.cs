using System.Numerics;
using Divine.Engine.Astronomy;
using Divine.Engine.Desktop;
using Divine.Engine.Desktop.Rendering;
using Divine.Engine.Input;
using Divine.Engine.Rendering;
using Divine.Engine.Terrain;

internal sealed class TerrainDemo(WindowApplication window, bool precision = false) : IDisposable
{
    private static readonly WorldPosition DistantSite = new(150_000_000_000, 0, 0);
    private bool _distant = precision, _recenter;
    private WorldPosition _focus;
    private FloatingOrigin? _origin;
    private const int Cells = 64, Radius = 3;
    private const float HeightScale = 72, InitialYaw = 0.35f, InitialPitch = 0.32f, InitialDistance = 117;
    private readonly TerrainChunkWindow _chunks = new(
        new TerrainChunkGrid(new TerrainNoise(42, 1.0 / 82, 6, persistence: 0.54), Cells), Radius, Radius);
    private static readonly LodSelector Selector = new([580, 300]);
    private readonly Dictionary<ChunkCoordinate, TerrainTile> _meshes = [];
    private readonly PerspectiveCamera _camera = new(50, 0.5f, 600);
    private ChunkCoordinate _center;
    private float _yaw = InitialYaw, _pitch = InitialPitch, _distance = InitialDistance;
    private bool _wire, _grid, _full, _levels;
    private SampleCanvas? _canvas;
    private ShaderProgram? _program;
    private ShaderProgram? _wireProgram;
    private ShadowMap? _shadows;
    private Mesh? _background;
    private ShadowCaster[] _casters = [];

    public void Update(InputState input)
    {
        if (!input.IsFocused)
            return;
        var keys = input.Keyboard;
        if (keys.WasPressed(Key.Space)) _wire = !_wire;
        if (keys.WasPressed(Key.G)) _grid = !_grid;
        if (keys.WasPressed(Key.D)) _full = !_full;
        if (keys.WasPressed(Key.B)) _levels = !_levels;
        if (keys.WasPressed(Key.P))
        {
            _distant = !_distant;
            _origin = null;
        }
        if (keys.WasPressed(Key.O)) _recenter = true;
        if (keys.WasPressed(Key.Right)) _center = _center with { X = _center.X + 1 };
        if (keys.WasPressed(Key.Left)) _center = _center with { X = _center.X - 1 };
        if (keys.WasPressed(Key.Down)) _center = _center with { Z = _center.Z + 1 };
        if (keys.WasPressed(Key.Up)) _center = _center with { Z = _center.Z - 1 };
        var drag = input.Mouse.IsDown(MouseButton.Left) ? input.MouseDelta : Vector2.Zero;
        _yaw = MathF.IEEERemainder(_yaw - drag.X * 0.006f, MathF.Tau);
        _pitch = Math.Clamp(_pitch + drag.Y * 0.005f, 0.18f, 1.35f);
        _distance = Math.Clamp(_distance - input.ScrollDelta.Y * 9, 40, 165);
        if (keys.WasPressed(Key.R))
        {
            _center = default;
            _yaw = InitialYaw;
            _pitch = InitialPitch;
            _distance = InitialDistance;
            _wire = _grid = _full = _levels = _distant = false;
            _origin = null;
            foreach (var tile in _meshes.Values)
                tile.Previous = -1;
        }
    }

    private void RefreshTerrain()
    {
        var changes = _chunks.MoveTo(_center);
        foreach (var key in changes.Removed)
        {
            _meshes[key].Dispose();
            _meshes.Remove(key);
        }
        foreach (var key in changes.Added)
        {
            var surface = new TerrainMesh(_chunks.Chunks[key], HeightScale);
            _meshes.Add(key, new TerrainTile(window, surface, Selector));
        }

        _casters = new ShadowCaster[_meshes.Count];
    }

    private FloatingOrigin PlaceTerrain()
    {
        if (_chunks.Center != _center)
            RefreshTerrain();
        else if (_origin is not null && !_recenter)
            return _origin;

        var site = _distant ? DistantSite : default;
        WorldPosition Corner(ChunkCoordinate key)
        {
            var chunk = _chunks.Chunks[key];
            return site + new Vector3d(chunk.OriginX, 0, chunk.OriginZ);
        }

        double half = _chunks.Chunks[_center].Grid.ChunkSize / 2;
        _focus = Corner(_center) + new Vector3d(half, 0, half);
        _origin ??= new FloatingOrigin(128, _focus);
        if (_recenter)
            _origin.Recenter(_focus);
        else
            _origin.Follow(_focus);
        _recenter = false;

        foreach (var (key, tile) in _meshes)
            tile.Model = Matrix4x4.CreateTranslation(_origin.ToLocal(Corner(key)));
        return _origin;
    }

    private void SelectLevels(Matrix4x4 vp, int width, int height, Vector3 localFocus)
    {
        int i = 0;
        bool dirty = false;
        foreach (var tile in _meshes.Values)
            dirty |= tile.Select(vp, width, height, _full, ref _casters[i++]);
        if (!dirty)
            return;
        var sun = new DirectionalLight(new Vector3(0.9f, -0.5f, 0.4f), new Vector3(1, 0.82f, 0.59f), 1.8f);
        _shadows!.Render(_casters, localFocus, 330, sun);
    }

    public void Draw(int width, int height)
    {
        _canvas ??= new SampleCanvas(window);
        var program = _wire
            ? _wireProgram ??= window.CreateShaderProgram(Vertex, Fragment, WireGeometry)
            : _program ??= window.CreateShaderProgram(Vertex, Fragment);
        _shadows ??= window.CreateShadowMap(2048);
        _background ??= window.CreateMesh(
        [
            new(new Vector3(-1, -1, 0), default), new(new Vector3(3, -1, 0), default),
            new(new Vector3(-1, 3, 0), default)
        ], [0, 1, 2]);
        var origin = PlaceTerrain();
        var localFocus = origin.ToLocal(_focus);
        var chunk = _chunks.Chunks[_center];
        var target = new Vector3(0, (float)chunk[Cells / 2, Cells / 2] * HeightScale + 4, 0);
        float radius = MathF.Cos(_pitch) * _distance;
        var eye = target + new Vector3(radius * MathF.Sin(_yaw), MathF.Sin(_pitch) * _distance, radius * MathF.Cos(_yaw));
        double ground = chunk.Grid.Noise.Sample2D(chunk.OriginX + Cells / 2 + eye.X, chunk.OriginZ + Cells / 2 + eye.Z);
        eye.Y = Math.Max(eye.Y, (float)ground * HeightScale + 10);
        _camera.LookAt(localFocus + eye, localFocus + target, Vector3.UnitY);
        float aspect = (float)width / height;
        var vp = _camera.GetViewProjection(aspect);
        SelectLevels(vp, width, height, localFocus);
        Matrix4x4.Invert(_camera.View, out var cameraToWorld);
        program.SetMatrix4("cameraToWorld", cameraToWorld);
        program.SetMatrix4("viewProjection", vp);
        program.SetVector3("localFocus", localFocus);
        program.SetShadowedLights(new Vector3(0.20f, 0.30f, 0.48f), _shadows);
        program.SetFloat("screenHeight", height);
        program.SetFloat("aspect", aspect);
        program.SetFloat("grid", _grid ? 1 : 0);
        program.SetFloat("sky", 1);
        _background.Draw();
        program.SetFloat("sky", 0);
        int triangles = 0, full = 0;
        Span<int> counts = stackalloc int[3];
        counts.Clear();
        foreach (var tile in _meshes.Values)
        {
            int level = tile.VisibleLevel;
            if (level < 0)
                continue;
            var mesh = tile.Group[level];
            program.SetMatrix4("model", tile.Model);
            program.SetFloat("detail", _levels ? level : -1);
            mesh.Draw();
            counts[level]++;
            triangles += mesh.TriangleCount;
            full += tile.Group[0].TriangleCount;
        }
        window.TriangleCounts = (triangles, full);

        const int white = 0xEBF4FF, muted = 0xA6BBD2, mint = 0x53E6CC;
        _canvas.Stroke(new(40, 32), new(48, 32), mint, 22);
        _canvas.Text(66, 22, "TERRAIN LOD", white, 3);
        _canvas.Text(304, 25, $"X {_center.X}  Z {_center.Z}", muted);
        _canvas.Text(492, 25, _full ? "FULL" : "AUTO", white);
        _canvas.Text(590, 25, $"FINE {counts[0]}", mint);
        _canvas.Text(710, 25, $"MID {counts[1]}", 0xFFB756);
        _canvas.Text(815, 25, $"LOW {counts[2]}", 0xBC97FF);
        _canvas.Text(945, 25, $"{triangles} OF {full} TRIS", white);
        if (_distant)
        {
            var step = _focus + new Vector3d(0.01, 0, 0);
            float early = (float)step.X - (float)_focus.X;
            float local = step.ToLocal(_focus).X;
            _canvas.Stroke(new(40, 74), new(48, 74), mint, 40);
            _canvas.Text(66, 67, $"X {_focus.X:F0} M   STEP 10 MM", white);
            _canvas.Text(480, 67, $"FLOAT {early * 1000:F0} MM", 0xFFB756);
            _canvas.Text(680, 67, $"DOUBLE {local * 1000:F0} MM", mint);
            // F6 keeps the depth test enabled. At equal depth the first stroke wins.
            _canvas.Stroke(new(40, 74), new(920, 74), 0x101D2C, 40);
        }
        _canvas.Text(40, 647, "P PRECISION", _distant ? mint : muted);
        _canvas.Text(210, 647, "O RECENTER", white);
        _canvas.Stroke(new(390, 654), new(398, 654), localFocus == Vector3.Zero ? mint : 0xFFB756, 18);
        _canvas.Text(416, 647, $"LOCAL X {localFocus.X:F0}  Z {localFocus.Z:F0} M", white);
        _canvas.Text(730, 647, $"SHIFT AT {origin.ShiftDistance:F0} M", muted);
        _canvas.Text(966, 647, $"SHIFTS {origin.ShiftCount}", mint);
        _canvas.Text(40, 683, "DRAG ORBIT", muted);
        _canvas.Text(192, 683, "WHEEL ZOOM", muted);
        _canvas.Text(338, 683, "ARROWS MOVE", muted);
        _canvas.Text(498, 683, "D FULL", _full ? mint : white);
        _canvas.Text(602, 683, "B LEVELS", _levels ? mint : white);
        _canvas.Text(725, 683, "SPACE WIRE", _wire ? mint : white);
        _canvas.Text(880, 683, "G GRID", _grid ? mint : white);
        _canvas.Text(1000, 683, "R RESET", muted);
        _canvas.Text(1134, 683, "F6 EXIT", muted);
        _canvas.Flush(width, height);
    }

    public void Dispose()
    {
        foreach (var mesh in _meshes.Values)
            mesh.Dispose();
        _background?.Dispose();
        _shadows?.Dispose();
        _program?.Dispose();
        _wireProgram?.Dispose();
        _canvas?.Dispose();
    }

    private const string Vertex = """
        #version 330 core
        layout(location = 0) in vec3 position;
        layout(location = 2) in vec2 texCoord;
        layout(location = 3) in vec3 normal;
        uniform mat4 model, viewProjection, cameraToWorld;
        uniform float sky;
        out Surface { vec3 world, n, ray; vec2 uv; noperspective vec3 bary; } v;
        void main() {
            v.world = (model * vec4(position, 1)).xyz;
            v.n = normal;
            v.uv = texCoord;
            v.bary = vec3(1);
            if (sky > 0.5) {
                gl_Position = vec4(position.xy, 0.99999, 1);
                vec4 farPoint = inverse(viewProjection) * vec4(position.xy, 1, 1);
                v.ray = farPoint.xyz / farPoint.w - cameraToWorld[3].xyz;
            } else {
                gl_Position = viewProjection * vec4(v.world, 1);
                v.ray = v.world - cameraToWorld[3].xyz;
            }
        }
        """;

    // The stitched border is irregular. Mark the actual three edges of each submitted triangle.
    private const string WireGeometry = """
        #version 330 core
        layout(triangles) in;
        layout(triangle_strip, max_vertices = 3) out;
        in Surface { vec3 world, n, ray; vec2 uv; noperspective vec3 bary; } source[];
        out Surface { vec3 world, n, ray; vec2 uv; noperspective vec3 bary; } v;
        void main() {
            for (int i = 0; i < 3; i++) {
                gl_Position = gl_in[i].gl_Position;
                v.world = source[i].world;
                v.n = source[i].n;
                v.ray = source[i].ray;
                v.uv = source[i].uv;
                v.bary = mat3(1)[i];
                EmitVertex();
            }
            EndPrimitive();
        }
        """;

    private static readonly string Fragment = "#version 330 core\n" + ShadowMap.FragmentSource + "\n" + Lighting.FragmentSource + "\n" + """
        in Surface { vec3 world, n, ray; vec2 uv; noperspective vec3 bary; } v;
        uniform float sky, aspect, screenHeight, grid, detail;
        uniform vec3 localFocus;
        out vec4 color;

        vec3 backdrop(vec3 dir) {
            float t = smoothstep(0.0, 0.36, dir.y);
            vec3 haze = mix(vec3(0.92, 0.86, 0.76), vec3(0.32, 0.58, 0.79), sqrt(t));
            float glow = pow(max(dot(dir, -divineSunDirection), 0.0), 9.0);
            return haze + vec3(0.22, 0.12, 0.03) * glow;
        }

        void main() {
            if (abs(gl_FragCoord.y / screenHeight - 0.5) > 0.412 * min(1.0, aspect * 0.5625))
                discard;
            vec3 world = v.world, ray = v.ray;
            vec3 mist = backdrop(normalize(ray));
            if (sky > 0.5) {
                color = vec4(mist, 1);
                return;
            }

            vec3 normal = normalize(v.n);
            float slope = 1.0 - normal.y;
            float altitude = world.y - slope * 18.0;
            vec3 base = mix(vec3(0.055, 0.21, 0.20), vec3(0.43, 0.58, 0.29), smoothstep(-24.0, 12.0, altitude));
            base = mix(base, vec3(0.62, 0.53, 0.40), smoothstep(7.0, 24.0, altitude));
            base = mix(base, vec3(0.39, 0.37, 0.36), smoothstep(0.12, 0.48, slope));
            base = mix(base, vec3(0.97, 0.98, 1), smoothstep(20.0, 30.0, altitude));
            vec3 rgb = base * sqrt(divineLight(world, normal));
            float distanceFade = smoothstep(25.0, 360.0, length(ray));
            vec2 offset = abs(world.xz - localFocus.xz);
            float border = smoothstep(165.0, 223.0, max(offset.x, offset.y));
            rgb = mix(rgb, mist, max(0.72 * distanceFade, border));

            if (detail >= 0.0) {
                vec3 tint = detail < 0.5 ? vec3(0.28, 0.97, 0.82)
                    : detail < 1.5 ? vec3(1, 0.66, 0.21) : vec3(0.69, 0.49, 1);
                rgb = tint * (0.45 + 0.55 * dot(rgb, vec3(0.3, 0.6, 0.1)));
            }
            vec3 footprint = max(fwidth(v.bary), vec3(0.0001));
            vec3 lines = v.bary / footprint;
            float triangle = 1.0 - smoothstep(0.1, 0.95, min(min(lines.x, lines.y), lines.z));
            float fade = 1.0 - smoothstep(0.32, 1.0, max(max(footprint.x, footprint.y), footprint.z));
            rgb = mix(rgb, vec3(0.02, 0.07, 0.12), triangle * fade * 0.85);
            vec2 seam = min(v.uv, 1.0 - v.uv) / max(fwidth(v.uv), vec2(0.00001));
            rgb = mix(rgb, vec3(1, 0.72, 0.25), grid * (1.0 - smoothstep(0.0, 1.8, min(seam.x, seam.y))));
            color = vec4(rgb, 1);
        }
        """;
}
