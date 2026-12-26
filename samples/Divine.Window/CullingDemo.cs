using System.Numerics;
using Divine.Engine.Desktop;
using Divine.Engine.Desktop.Rendering;
using Divine.Engine.Rendering;

internal sealed class CullingDemo(WindowApplication window)
{
    private const string VertexSource = """
        #version 330 core
        layout(location = 0) in vec3 position;
        layout(location = 2) in vec2 texCoord;
        layout(location = 3) in vec3 normal;
        uniform mat4 transform;
        uniform float tower;
        uniform float floors;
        flat out vec2 details;
        out vec2 uv;
        flat out vec3 face;
        void main()
        {
            details = vec2(tower, floors);
            gl_Position = transform * vec4(position, 1.0);
            uv = texCoord;
            face = normal;
        }
        """;

    private const string InstancedVertexSource = """
        #version 330 core
        layout(location = 0) in vec3 position;
        layout(location = 2) in vec2 texCoord;
        layout(location = 3) in vec3 normal;
        layout(location = 4) in mat4 instanceTransform;
        layout(location = 8) in vec4 instanceData;
        flat out vec2 details;
        out vec2 uv;
        flat out vec3 face;
        void main()
        {
            details = instanceData.xy;
            gl_Position = instanceTransform * vec4(position, 1.0);
            uv = texCoord;
            face = normal;
        }
        """;

    private const string FragmentSource = """
        #version 330 core
        in vec2 uv;
        flat in vec3 face;
        flat in vec2 details;
        out vec4 color;
        void main()
        {
            // Fixed window patterns make the same frame directly comparable in both modes.
            float tower = details.x;
            float floors = details.y;
            float seed = fract(tower * 0.618034);
            vec3 light = seed < 0.16 ? vec3(1.0, 0.66, 0.31)
                : mix(vec3(0.20, 0.91, 1.0), vec3(0.64, 0.52, 1.0), seed);
            vec2 edge = min(uv, 1.0 - uv) / fwidth(uv);
            float rim = 1.0 - smoothstep(0.0, 1.45, min(edge.x, edge.y));
            vec3 rgb = vec3(0.12, 0.20, 0.32) + 0.11 * light;
            if (face.y < 0.5)
            {
                vec2 pane = uv * vec2(5.0, floors);
                vec2 cell = floor(pane);
                float on = step(0.56, fract(sin(dot(cell, vec2(42.3, 73.1)) + tower) * 517.3));
                vec2 mask = smoothstep(vec2(0.26, 0.20), vec2(0.39, 0.32), abs(fract(pane) - 0.5));
                rgb = vec3(0.035, 0.070, 0.14) * (1.0 + 0.5 * abs(face.z));
                rgb += light * (1.0 - max(mask.x, mask.y)) * (0.08 + 0.8 * on) * (1.0 - 0.75 * uv.y);
            }
            rgb += rim * light * (face.y > 0.5 ? 0.78 : 0.26);
            float fog = smoothstep(7.0, 37.0, 1.0 / gl_FragCoord.w);
            color = vec4(mix(rgb, vec3(10, 18, 32) / 255.0, fog), 1.0);
        }
        """;

    private readonly PerspectiveCamera _camera = new(48f, 0.1f, 100f);
    private readonly (Matrix4x4 Model, int Floors)[] _towers = CreateTowers();
    private const int Size = 21;
    private readonly MeshInstance[] _instances = new MeshInstance[Size * Size];
    private ShaderProgram? _program, _instancedProgram;

    public bool Active { get; set; }
    public bool Instanced { get; set; } = true;
    public bool Enabled { get; set; } = true;

    private static (Matrix4x4, int)[] CreateTowers()
    {
        var towers = new (Matrix4x4, int)[Size * Size];
        for (int i = 0; i < towers.Length; i++)
        {
            int x = i % Size - Size / 2;
            int z = i / Size - Size / 2;
            int floors = 3 + (i * 73 + i * i * 17) % 101 % 19;
            float halfHeight = floors * 0.1f;
            var model = Matrix4x4.CreateScale(0.66f, halfHeight, 0.66f)
                * Matrix4x4.CreateTranslation(x * 2.1f, halfHeight, z * 2.1f);
            towers[i] = (model, floors);
        }
        return towers;
    }

    public void Draw(Mesh cube, Vector3 eye, float aspect)
    {
        var program = Instanced
            ? _instancedProgram ??= window.CreateShaderProgram(InstancedVertexSource, FragmentSource)
            : _program ??= window.CreateShaderProgram(VertexSource, FragmentSource);
        _camera.LookAt(eye * 1.6f + new Vector3(0, 5, 0), new Vector3(0, 1.3f, 0), Vector3.UnitY);
        var viewProjection = _camera.GetViewProjection(aspect);
        int submitted = 0, draws = 0;
        for (int i = 0; i < _towers.Length; i++)
        {
            var transform = _towers[i].Model * viewProjection;
            if (Enabled && !cube.Bounds.IntersectsFrustum(transform))
                continue;

            // Preserve the original tower ID even when culling compacts the batch.
            if (Instanced)
                _instances[submitted] = new MeshInstance(transform, new Vector4(i, _towers[i].Floors, 0, 0));
            else
            {
                program.SetMatrix4("transform", transform);
                program.SetFloat("tower", i);
                program.SetFloat("floors", _towers[i].Floors);
                cube.Draw();
                draws++;
            }
            submitted++;
        }

        if (Instanced && submitted > 0)
        {
            program.Use();
            cube.DrawInstanced(_instances, submitted);
            draws++;
        }
        window.InstanceCounts = (submitted, _towers.Length);
        window.DrawCounts = (draws, submitted);
    }

    public void Shutdown()
    {
        _instancedProgram?.Dispose();
        _program?.Dispose();
    }
}
