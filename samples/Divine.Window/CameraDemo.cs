using System.Numerics;
using Divine.Engine.Desktop;
using Divine.Engine.Desktop.Rendering;
using Divine.Engine.Input;
using Divine.Engine.Rendering;

internal sealed class CameraDemo(WindowApplication window)
{
    private const string VertexSource = """
        #version 330 core
        layout(location = 0) in vec3 position;
        layout(location = 1) in vec3 vertexColor;
        layout(location = 2) in vec2 texCoord;
        layout(location = 3) in vec3 normal;
        uniform mat4 viewProjection;
        out vec3 worldPosition;
        out vec3 worldNormal;
        out vec3 tint;
        out vec2 uv;
        void main()
        {
            gl_Position = viewProjection * vec4(position, 1.0);
            worldPosition = position;
            worldNormal = normal;
            tint = vertexColor;
            uv = texCoord;
        }
        """;

    private static readonly string FragmentSource = "#version 330 core\n" + ShadowMap.FragmentSource + "\n" + Lighting.FragmentSource + "\n" + """
        in vec3 worldPosition;
        in vec3 worldNormal;
        in vec3 tint;
        in vec2 uv;
        uniform vec4 baseColor;
        uniform sampler2D baseTexture;
        uniform float useBaseTexture;
        uniform float drawGrid;
        uniform float lit;
        uniform float lamp;
        out vec4 color;
        void main()
        {
            if (lamp > 0.5)
            {
                vec3 rgb = divinePointColor[int(lamp) - 1];
                color = vec4(mix(rgb / max(max(rgb.r, rgb.g), rgb.b), vec3(1.0), 0.4) * tint, 1.0);
                return;
            }

            vec3 light = lit > 0.5 ? divineLight(worldPosition, worldNormal) : vec3(1.0);
            if (drawGrid > 0.5)
            {
                // A fixed world-space grid makes changes in distance and angle visible.
                vec2 line = abs(fract(uv - 0.5) - 0.5) / fwidth(uv);
                float fade = 1.0 - smoothstep(1.0, 9.0, length(uv));
                float grid = 1.0 - smoothstep(0.0, 1.2, min(line.x, line.y));
                vec3 navy = vec3(10, 18, 32) / 255.0;
                vec3 lines = vec3(0.10, 0.21, 0.36) * fade * grid;
                vec3 floorColor = navy + lines;
                if (lit > 0.5)
                    floorColor = mix(navy, (vec3(0.18) + lines) * sqrt(light), fade);
                color = vec4(floorColor, 1.0);
                return;
            }

            // The unlit view retains the original painted face tints for comparison.
            vec4 face = baseColor * vec4(lit > 0.5 ? sqrt(light) : tint, 1.0);
            if (useBaseTexture > 0.5)
                face *= texture(baseTexture, uv);
            vec2 edge = min(uv, 1.0 - uv) / fwidth(uv);
            float inside = smoothstep(0.0, 1.6, min(edge.x, edge.y));
            vec3 rim = lit > 0.5 ? 0.85 * sqrt(light) : vec3(0.55, 0.86, 1.0);
            color = vec4(mix(rim, face.rgb, inside), face.a);
        }
        """;

    private readonly LodDemo _globe = new(window);
    private readonly CullingDemo _city = new(window);
    private readonly PerspectiveCamera _camera = new(48f, 0.1f, 50f);
    private ShaderProgram? _program;
    private Mesh? _cube;
    private Mesh? _grid;
    private float _yaw, _pitch, _distance;
    private bool _descending;
    private Vector3 _movement;
    private bool _textured = true;
    private Texture2D? _lagoon, _magma;
    private (Material Textured, Material Solid)[] _presets = [];
    private int _selected;
    private ShadowMap? _shadows;
    private ShadowCaster[] _casters = [];
    private bool _castShadows = true;
    private float _renderedAngle = float.NaN;
    private bool _lit, _animateLights;
    private float _lightAngle;

    public bool Active { get; private set; }

    public void Initialize(Material sunset)
    {
        Reset();
        _program = window.CreateShaderProgram(VertexSource, FragmentSource);
        // Assign the depth sampler a different unit from the material even on the first unlit draw.
        _program.SetLights(Vector3.Zero);
        _lagoon = TriangleRenderer.LoadTexture(window, "Lagoon");
        _magma = TriangleRenderer.LoadTexture(window, "Magma");
        _presets = [
            (sunset, new Material(Vector4.One)),
            (new Material(new Vector4(0.88f, 1f, 1f, 1f), _lagoon), new Material(new Vector4(0.15f, 0.88f, 0.82f, 1f))),
            (new Material(new Vector4(1f, 0.9f, 0.8f, 1f), _magma), new Material(new Vector4(1f, 0.32f, 0.1f, 1f)))
        ];
        _cube = CreateCube();
        _casters = [new ShadowCaster(_cube, Matrix4x4.Identity)];

        static MeshVertex Ground(float x, float z) => new(new Vector3(x, -1.3f, z), Vector3.One, new Vector2(x, z), Vector3.UnitY);
        _grid = window.CreateMesh([
            Ground(-10, -10), Ground(-10, 10), Ground(10, 10), Ground(10, -10)
        ], [0, 1, 2, 0, 2, 3]);
    }

    private Mesh CreateCube()
    {
        // Each face has its own UV seam and a distinct tint, including the back faces.
        var vertices = new List<MeshVertex>(24);
        var indices = new List<uint>(36);
        void Face(Vector3 right, Vector3 up, Vector3 color)
        {
            Vector3 center = Vector3.Cross(right, up);
            uint i = (uint)vertices.Count;
            vertices.Add(new(center - right + up, color, Vector2.Zero, center));
            vertices.Add(new(center - right - up, color, Vector2.UnitY, center));
            vertices.Add(new(center + right - up, color, Vector2.One, center));
            vertices.Add(new(center + right + up, color, Vector2.UnitX, center));
            indices.AddRange([i, i + 1, i + 2, i, i + 2, i + 3]);
        }

        Face(Vector3.UnitX, Vector3.UnitY, Vector3.One);
        Face(-Vector3.UnitZ, Vector3.UnitY, new(0.52f, 0.60f, 0.88f));
        Face(Vector3.UnitX, -Vector3.UnitZ, new(0.85f, 0.95f, 1f));
        Face(-Vector3.UnitX, Vector3.UnitY, new(0.88f, 0.62f, 1f));
        Face(Vector3.UnitZ, Vector3.UnitY, new(0.64f, 0.83f, 1f));
        Face(Vector3.UnitX, Vector3.UnitZ, new(0.45f, 0.38f, 0.72f));
        return window.CreateMesh(vertices.ToArray(), indices.ToArray());
    }

    private void Reset()
    {
        _globe.Reset();
        _descending = false;
        _yaw = 0.56f;
        _pitch = 0.40f;
        _distance = 5.6f;
        _lightAngle = 0;
        _animateLights = false;
    }

    public void UpdateInput(InputState input)
    {
        _movement = Vector3.Zero;
        if (!input.IsFocused)
            return;

        var keys = input.Keyboard;
        if (keys.WasPressed(Key.C))
        {
            Active = !Active;
            _city.Active = _globe.Active = false;
            _descending = false;
            window.DrawCounts = window.InstanceCounts = window.TriangleCounts = null;
            window.DepthTestingEnabled = Active;
        }
        if (!Active)
            return;

        if (keys.WasPressed(Key.V))
        {
            _city.Active = !_city.Active;
            _globe.Active = false;
            _descending = false;
            window.DrawCounts = window.InstanceCounts = window.TriangleCounts = null;
        }
        if (keys.WasPressed(Key.G))
        {
            _globe.Active = !_globe.Active;
            _globe.Reset();
            _city.Active = false;
            _descending = false;
            window.DrawCounts = window.InstanceCounts = window.TriangleCounts = null;
        }
        if (_globe.Active)
        {
            if (keys.WasPressed(Key.P))
                _descending = !_descending;
            if (keys.WasPressed(Key.D))
                _globe.Automatic = !_globe.Automatic;
            if (keys.WasPressed(Key.B))
                _globe.ShowLevels = !_globe.ShowLevels;
        }
        else if (_city.Active)
        {
            if (keys.WasPressed(Key.F))
                _city.Enabled = !_city.Enabled;
            if (keys.WasPressed(Key.I))
                _city.Instanced = !_city.Instanced;
        }
        else
        {
            if (keys.WasPressed(Key.L))
                _lit = !_lit;
            if (keys.WasPressed(Key.H) && _lit)
                _castShadows = !_castShadows;
            if (keys.WasPressed(Key.P) && _lit)
                _animateLights = !_animateLights;
            if (keys.WasPressed(Key.D1))
                _selected = 0;
            if (keys.WasPressed(Key.D2))
                _selected = 1;
            if (keys.WasPressed(Key.D3))
                _selected = 2;
            if (keys.WasPressed(Key.T))
                _textured = !_textured;
        }
        if (keys.WasPressed(Key.R))
        {
            Reset();
            return;
        }

        int Axis(Key positive, Key negative) => (keys.IsDown(positive) ? 1 : 0) - (keys.IsDown(negative) ? 1 : 0);
        _movement = new Vector3(Axis(Key.Right, Key.Left), Axis(Key.Up, Key.Down), Axis(Key.S, Key.W));
        if (_movement.Z != 0 || input.ScrollDelta.Y != 0)
            _descending = false;
        var drag = input.Mouse.IsDown(MouseButton.Left) ? input.MouseDelta : Vector2.Zero;
        Orbit(-drag.X * 0.006f, drag.Y * 0.006f, -input.ScrollDelta.Y * 0.45f);
    }

    private void Orbit(float yaw, float pitch, float distance)
    {
        _yaw = MathF.IEEERemainder(_yaw + yaw, MathF.Tau);
        _pitch = Math.Clamp(_pitch + pitch, 0.05f, 1.48f);
        // Continue past the orbit limit only for the globe. Each wheel notch advances one flight step.
        float minimum = _globe.Active ? 2.5f - PlanetDescent.Steps * 0.45f : 2.5f;
        _distance = Math.Clamp(_distance + distance, minimum, 12f);
        if (_distance == minimum)
            _descending = false;
    }

    public void Draw(int width, int height)
    {
        // Events can wake the window several times per frame. Integrate held keys once per draw.
        float dt = Math.Min((float)window.Timing.Delta.TotalSeconds, 0.1f);
        float zoom = _movement.Z * 4f;
        if (_descending)
        {
            // Slow down near the terrain and again as the core fills the view.
            float step = (2.5f - _distance) / 0.45f;
            zoom = step is >= 13 and < 21 || step >= 29 ? -0.45f : -0.95f;
        }
        Orbit(_movement.X * 1.5f * dt, _movement.Y * dt, zoom * dt);

        float orbitDistance = Math.Max(2.5f, _distance);
        float radius = orbitDistance * MathF.Cos(_pitch);
        var eye = new Vector3(radius * MathF.Sin(_yaw), orbitDistance * MathF.Sin(_pitch), radius * MathF.Cos(_yaw));
        if (_globe.Active)
        {
            _globe.Draw(eye, width, height, (orbitDistance - _distance) / 0.45f);
            return;
        }
        if (_city.Active)
        {
            _city.Draw(_cube!, eye, (float)width / height);
            return;
        }
        _camera.LookAt(eye, Vector3.Zero, Vector3.UnitY);
        var viewProjection = _camera.GetViewProjection((float)width / height);
        _program!.SetMatrix4("viewProjection", viewProjection);
        _program.SetFloat("lit", _lit ? 1 : 0);
        _program.SetFloat("lamp", 0);
        Span<PointLight> lamps = stackalloc PointLight[2];
        if (_lit)
        {
            if (_animateLights)
                _lightAngle = (_lightAngle + dt * 0.9f) % MathF.Tau;
            var orbit = Matrix4x4.CreateRotationY(_lightAngle);
            lamps[0] = new(Vector3.Transform(new Vector3(-1.6f, -0.25f, 1.8f), orbit), new(1f, 0.17f, 0.035f), 4, 6);
            lamps[1] = new(Vector3.Transform(new Vector3(2.1f, -0.25f, -0.3f), orbit), new(0.025f, 0.55f, 1f), 4, 6);
            var sun = new DirectionalLight(Vector3.TransformNormal(new Vector3(1.15f, -1f, -0.25f), orbit),
                new Vector3(0.80f, 0.87f, 1f), 1.4f);
            var ambient = new Vector3(0.045f, 0.055f, 0.09f);
            if (_castShadows)
            {
                _shadows ??= window.CreateShadowMap(512, lamps.Length);
                // Only the lights move in this scene. Camera and material changes reuse the depth layers.
                if (_renderedAngle != _lightAngle)
                {
                    _shadows.Render(_casters, Vector3.Zero, 6, sun, lamps);
                    _renderedAngle = _lightAngle;
                }
                _program.SetShadowedLights(ambient, _shadows);
            }
            else
            {
                _program.SetLights(ambient, sun, lamps);
            }
        }

        var preset = _presets[_selected];
        _program.SetMaterial(_textured ? preset.Textured : preset.Solid);
        _program.SetFloat("drawGrid", 0);
        _cube!.Draw();
        _program.SetFloat("drawGrid", 1);
        _grid!.Draw();
        if (_lit)
        {
            // Draw small markers at the actual light positions using the same mesh.
            for (int i = 0; i < lamps.Length; i++)
            {
                var model = Matrix4x4.CreateScale(0.085f) * Matrix4x4.CreateTranslation(lamps[i].Position);
                _program.SetFloat("lamp", i + 1);
                _cube.DrawIfVisible(_program, "viewProjection", model * viewProjection);
            }
        }
    }

    public void Shutdown()
    {
        _globe.Shutdown();
        _city.Shutdown();
        _shadows?.Dispose();
        _grid?.Dispose();
        _cube?.Dispose();
        _magma?.Dispose();
        _lagoon?.Dispose();
        _program?.Dispose();
    }
}
