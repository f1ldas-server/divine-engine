using System.Numerics;
using Divine.Engine.Desktop;
using Divine.Engine.Desktop.Rendering;
using Divine.Engine.Input;
using Divine.Engine.Rendering;
using Divine.Engine.Terrain;

internal sealed class TerrainDemo(WindowApplication window) : IDisposable
{
    private const int Cells = 64, Radius = 3;
    private const float HeightScale = 72, InitialYaw = 0.35f, InitialPitch = 0.32f, InitialDistance = 117;
    private readonly TerrainChunkWindow _chunks = new(
        new TerrainChunkGrid(new TerrainNoise(42, 1.0 / 82, 6, persistence: 0.54), Cells), Radius, Radius);
    private readonly Dictionary<ChunkCoordinate, Mesh> _meshes = [];
    private readonly PerspectiveCamera _camera = new(50, 0.5f, 600);
    private ChunkCoordinate _center;
    private float _yaw = InitialYaw, _pitch = InitialPitch, _distance = InitialDistance;
    private bool _wire, _grid;
    private SampleCanvas? _canvas;
    private ShaderProgram? _program;
    private ShadowMap? _shadows;
    private Mesh? _background;
    private ShadowCaster[] _tiles = [];

    public void Update(InputState input)
    {
        if (!input.IsFocused)
            return;
        var keys = input.Keyboard;
        if (keys.WasPressed(Key.Space)) _wire = !_wire;
        if (keys.WasPressed(Key.G)) _grid = !_grid;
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
            _wire = _grid = false;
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
            _meshes.Add(key, window.CreateTerrainMesh(surface));
        }

        // Translate only by small whole cell offsets, keeping the center chunk around the origin.
        _tiles = new ShadowCaster[_meshes.Count];
        int i = 0;
        foreach (var (key, mesh) in _meshes)
        {
            var model = Matrix4x4.CreateTranslation(
                (key.X - _center.X) * Cells - Cells / 2, 0, (key.Z - _center.Z) * Cells - Cells / 2);
            _tiles[i++] = new ShadowCaster(mesh, model);
        }
        var sun = new DirectionalLight(new Vector3(0.9f, -0.5f, 0.4f), new Vector3(1, 0.82f, 0.59f), 1.8f);
        _shadows!.Render(_tiles, Vector3.Zero, 330, sun);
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
        if (_chunks.Center != _center)
            RefreshTerrain();

        var chunk = _chunks.Chunks[_center];
        var target = new Vector3(0, (float)chunk[Cells / 2, Cells / 2] * HeightScale + 4, 0);
        float radius = MathF.Cos(_pitch) * _distance;
        var eye = target + new Vector3(radius * MathF.Sin(_yaw), MathF.Sin(_pitch) * _distance, radius * MathF.Cos(_yaw));
        double ground = chunk.Grid.Noise.Sample2D(chunk.OriginX + Cells / 2 + eye.X, chunk.OriginZ + Cells / 2 + eye.Z);
        eye.Y = Math.Max(eye.Y, (float)ground * HeightScale + 10);
        _camera.LookAt(eye, target, Vector3.UnitY);
        float aspect = (float)width / height;
        var vp = _camera.GetViewProjection(aspect);
        Matrix4x4.Invert(_camera.View, out var cameraToWorld);
        _program.SetMatrix4("cameraToWorld", cameraToWorld);
        _program.SetMatrix4("viewProjection", vp);
        _program.SetShadowedLights(new Vector3(0.20f, 0.30f, 0.48f), _shadows);
        _program.SetFloat("screenHeight", height);
        _program.SetFloat("aspect", aspect);
        _program.SetFloat("cells", Cells);
        _program.SetFloat("wire", _wire ? 1 : 0);
        _program.SetFloat("grid", _grid ? 1 : 0);
        _program.SetFloat("sky", 1);
        _background.Draw();
        _program.SetFloat("sky", 0);
        int triangles = 0;
        foreach (var tile in _tiles)
        {
            if (!tile.Mesh.Bounds.IntersectsFrustum(tile.Model * vp))
                continue;
            _program.SetMatrix4("model", tile.Model);
            tile.Mesh.Draw();
            triangles += tile.Mesh.TriangleCount;
        }

        const int white = 0xEBF4FF, muted = 0xA6BBD2, mint = 0x53E6CC;
        _canvas.Stroke(new(40, 32), new(48, 32), mint, 22);
        _canvas.Text(66, 22, "TERRAIN MESH", white, 3);
        _canvas.Text(390, 25, $"X {_center.X}   Z {_center.Z}", mint);
        _canvas.Text(670, 25, $"{_tiles.Length} CHUNKS", muted);
        _canvas.Text(905, 25, $"{triangles} TRIANGLES DRAWN", white);
        _canvas.Text(40, 683, "DRAG  ORBIT", muted);
        _canvas.Text(245, 683, "WHEEL  ZOOM", muted);
        _canvas.Text(448, 683, "ARROWS  MOVE", muted);
        _canvas.Text(665, 683, "SPACE  WIRE", _wire ? mint : white);
        _canvas.Text(852, 683, "G  GRID", _grid ? mint : white);
        _canvas.Text(992, 683, "R  RESET", muted);
        _canvas.Text(1144, 683, "F6  EXIT", muted);
        _canvas.Flush(width, height);
    }

    public void Dispose()
    {
        foreach (var mesh in _meshes.Values)
            mesh.Dispose();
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
        uniform mat4 model, viewProjection, cameraToWorld;
        uniform float sky;
        out vec3 world, n, ray;
        out vec2 uv;
        void main() {
            world = (model * vec4(position, 1)).xyz;
            n = normal;
            uv = texCoord;
            if (sky > 0.5) {
                gl_Position = vec4(position.xy, 0.99999, 1);
                vec4 farPoint = inverse(viewProjection) * vec4(position.xy, 1, 1);
                ray = farPoint.xyz / farPoint.w - cameraToWorld[3].xyz;
            } else {
                gl_Position = viewProjection * vec4(world, 1);
                ray = world - cameraToWorld[3].xyz;
            }
        }
        """;

    private static readonly string Fragment = "#version 330 core\n" + ShadowMap.FragmentSource + "\n" + Lighting.FragmentSource + "\n" + """
        in vec3 world, n, ray;
        in vec2 uv;
        uniform float sky, aspect, screenHeight, cells, wire, grid;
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
            vec3 mist = backdrop(normalize(ray));
            if (sky > 0.5) {
                color = vec4(mist, 1);
                return;
            }

            vec3 normal = normalize(n);
            float slope = 1.0 - normal.y;
            float altitude = world.y - slope * 18.0;
            vec3 base = mix(vec3(0.055, 0.21, 0.20), vec3(0.43, 0.58, 0.29), smoothstep(-24.0, 12.0, altitude));
            base = mix(base, vec3(0.62, 0.53, 0.40), smoothstep(7.0, 24.0, altitude));
            base = mix(base, vec3(0.39, 0.37, 0.36), smoothstep(0.12, 0.48, slope));
            base = mix(base, vec3(0.97, 0.98, 1), smoothstep(20.0, 30.0, altitude));
            vec3 rgb = base * sqrt(divineLight(world, normal));
            float distanceFade = smoothstep(25.0, 360.0, length(ray));
            float border = smoothstep(165.0, 223.0, max(abs(world.x), abs(world.z)));
            rgb = mix(rgb, mist, max(0.72 * distanceFade, border));

            vec2 p = uv * cells;
            vec3 edges = vec3(p, p.x + p.y);
            vec3 footprint = max(fwidth(edges), vec3(0.0001));
            vec3 lines = abs(fract(edges + 0.5) - 0.5) / footprint;
            float triangle = 1.0 - smoothstep(0.15, 1.0, min(min(lines.x, lines.y), lines.z));
            float fade = 1.0 - smoothstep(0.22, 0.75, max(footprint.x, footprint.y));
            rgb = mix(rgb, vec3(0.02, 0.07, 0.12), wire * triangle * fade * 0.85);
            vec2 seam = min(p, cells - p) / footprint.xy;
            rgb = mix(rgb, vec3(1, 0.72, 0.25), grid * (1.0 - smoothstep(0.0, 1.8, min(seam.x, seam.y))));
            color = vec4(rgb, 1);
        }
        """;
}
