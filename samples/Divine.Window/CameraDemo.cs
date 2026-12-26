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
        uniform mat4 viewProjection;
        out vec3 tint;
        out vec2 uv;
        void main()
        {
            gl_Position = viewProjection * vec4(position, 1.0);
            tint = vertexColor;
            uv = texCoord;
        }
        """;

    private const string FragmentSource = """
        #version 330 core
        in vec3 tint;
        in vec2 uv;
        uniform vec4 baseColor;
        uniform sampler2D baseTexture;
        uniform float useBaseTexture;
        uniform float drawGrid;
        out vec4 color;
        void main()
        {
            if (drawGrid > 0.5)
            {
                // A fixed world-space grid makes changes in distance and angle visible.
                vec2 line = abs(fract(uv - 0.5) - 0.5) / fwidth(uv);
                float fade = 1.0 - smoothstep(1.0, 9.0, length(uv));
                float grid = 1.0 - smoothstep(0.0, 1.2, min(line.x, line.y));
                vec3 navy = vec3(10, 18, 32) / 255.0;
                color = vec4(navy + vec3(0.10, 0.21, 0.36) * fade * grid, 1.0);
                return;
            }

            vec4 face = baseColor * vec4(tint, 1.0);
            if (useBaseTexture > 0.5)
                face *= texture(baseTexture, uv);
            vec2 edge = min(uv, 1.0 - uv) / fwidth(uv);
            float inside = smoothstep(0.0, 1.6, min(edge.x, edge.y));
            color = vec4(mix(vec3(0.55, 0.86, 1.0), face.rgb, inside), face.a);
        }
        """;

    private readonly PerspectiveCamera _camera = new(48f, 0.1f, 50f);
    private ShaderProgram? _program;
    private Mesh? _cube;
    private Mesh? _grid;
    private float _yaw, _pitch, _distance;
    private Vector3 _movement;
    private bool _textured = true;
    private Texture2D? _lagoon, _magma;
    private (Material Textured, Material Solid)[] _presets = [];
    private int _selected;

    public bool Active { get; private set; }

    public void Initialize(Material sunset)
    {
        Reset();
        _program = window.CreateShaderProgram(VertexSource, FragmentSource);
        _lagoon = TriangleRenderer.LoadTexture(window, "Lagoon");
        _magma = TriangleRenderer.LoadTexture(window, "Magma");
        _presets = [
            (sunset, new Material(Vector4.One)),
            (new Material(new Vector4(0.88f, 1f, 1f, 1f), _lagoon), new Material(new Vector4(0.15f, 0.88f, 0.82f, 1f))),
            (new Material(new Vector4(1f, 0.9f, 0.8f, 1f), _magma), new Material(new Vector4(1f, 0.32f, 0.1f, 1f)))
        ];
        _cube = CreateCube();

        static MeshVertex Ground(float x, float z) => new(new Vector3(x, -1.3f, z), Vector3.One, new Vector2(x, z));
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
            vertices.Add(new(center - right + up, color, Vector2.Zero));
            vertices.Add(new(center - right - up, color, Vector2.UnitY));
            vertices.Add(new(center + right - up, color, Vector2.One));
            vertices.Add(new(center + right + up, color, Vector2.UnitX));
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
        _yaw = 0.56f;
        _pitch = 0.40f;
        _distance = 5.6f;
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
            window.DepthTestingEnabled = Active;
        }
        if (!Active)
            return;

        if (keys.WasPressed(Key.D1))
            _selected = 0;
        if (keys.WasPressed(Key.D2))
            _selected = 1;
        if (keys.WasPressed(Key.D3))
            _selected = 2;
        if (keys.WasPressed(Key.T))
            _textured = !_textured;
        if (keys.WasPressed(Key.R))
        {
            Reset();
            return;
        }

        int Axis(Key positive, Key negative) => (keys.IsDown(positive) ? 1 : 0) - (keys.IsDown(negative) ? 1 : 0);
        _movement = new Vector3(Axis(Key.Right, Key.Left), Axis(Key.Up, Key.Down), Axis(Key.S, Key.W));
        var drag = input.Mouse.IsDown(MouseButton.Left) ? input.MouseDelta : Vector2.Zero;
        Orbit(-drag.X * 0.006f, drag.Y * 0.006f, -input.ScrollDelta.Y * 0.45f);
    }

    private void Orbit(float yaw, float pitch, float distance)
    {
        _yaw = MathF.IEEERemainder(_yaw + yaw, MathF.Tau);
        _pitch = Math.Clamp(_pitch + pitch, 0.05f, 1.48f);
        _distance = Math.Clamp(_distance + distance, 2.5f, 12f);
    }

    public void Draw(int width, int height)
    {
        // Events can wake the window several times per frame. Integrate held keys once per draw.
        float dt = Math.Min((float)window.Timing.Delta.TotalSeconds, 0.1f);
        Orbit(_movement.X * 1.5f * dt, _movement.Y * dt, _movement.Z * 4f * dt);

        float radius = _distance * MathF.Cos(_pitch);
        var eye = new Vector3(radius * MathF.Sin(_yaw), _distance * MathF.Sin(_pitch), radius * MathF.Cos(_yaw));
        _camera.LookAt(eye, Vector3.Zero, Vector3.UnitY);
        _program!.SetMatrix4("viewProjection", _camera.GetViewProjection((float)width / height));
        var preset = _presets[_selected];
        _program.SetMaterial(_textured ? preset.Textured : preset.Solid);
        _program.SetFloat("drawGrid", 0);
        _cube!.Draw();
        _program.SetFloat("drawGrid", 1);
        _grid!.Draw();
    }

    public void Shutdown()
    {
        _grid?.Dispose();
        _cube?.Dispose();
        _magma?.Dispose();
        _lagoon?.Dispose();
        _program?.Dispose();
    }
}
