using System.Numerics;
using Divine.Engine.Desktop;
using Divine.Engine.Desktop.Rendering;
using Divine.Engine.Rendering;

internal sealed class LodDemo(WindowApplication window)
{
    private const string VertexSource = """
        #version 330 core
        layout(location = 0) in vec3 position;
        layout(location = 4) in mat4 model;
        layout(location = 8) in vec4 data;
        uniform mat4 view;
        uniform mat4 projection;
        out vec3 local;
        out vec3 normal;
        out vec3 toEye;
        flat out vec2 body;
        void main()
        {
            vec4 eye = view * (model * vec4(position, 1));
            gl_Position = projection * eye;
            local = position;
            normal = mat3(view) * position;
            toEye = -eye.xyz;
            body = data.xy;
        }
        """;

    private const string FragmentSource = """
        #version 330 core
        in vec3 local;
        in vec3 normal;
        in vec3 toEye;
        flat in vec2 body;
        uniform float showLevels;
        out vec4 color;

        """ + "\n" + NoiseSource + "\n" + """
        void main()
        {
            vec3 n = normalize(normal), v = normalize(toEye);
            vec3 sun = normalize(vec3(-0.74, 0.58, 0.48));
            float light = max(dot(n, sun), 0.0);
            float rim = pow(1.0 - clamp(dot(n, v), 0.0, 1.0), 3.0);
            vec3 p = normalize(local);
            vec3 rgb;
            if (showLevels > 0.5)
            {
                vec3 tint = body.y < 0.5 ? vec3(0.22, 0.98, 0.82)
                    : body.y < 1.5 ? vec3(1.0, 0.62, 0.15) : vec3(0.72, 0.46, 1.0);
                rgb = tint * (0.56 + 0.44 * light);
            }
            else if (body.x == 0.0)
            {
                float h = terrain(p * 3.6);
                float land = smoothstep(0.524, 0.536, h);
                vec3 sea = mix(vec3(0.018, 0.11, 0.36), vec3(0.03, 0.82, 0.84), smoothstep(0.39, 0.54, h));
                vec3 rock = mix(vec3(0.25, 0.53, 0.28), vec3(0.83, 0.69, 0.46), smoothstep(0.56, 0.77, h));
                vec3 surface = mix(sea, rock, land);
                surface = mix(surface, vec3(0.89, 0.97, 1), smoothstep(0.97, 1.06, abs(p.y) + 0.23 * h));
                float cloud = terrain(p * vec3(4.0, 9.0, 4.0) + 7.0);
                surface = mix(surface, vec3(0.96, 0.98, 1), smoothstep(0.53, 0.72, cloud));
                rgb = surface * (0.08 + 1.16 * sqrt(light));
                rgb += vec3(0.59, 0.88, 1) * (1.0 - land) * pow(max(dot(reflect(-sun, n), v), 0.0), 46.0);
                rgb += vec3(0.19, 0.60, 1.0) * rim * (0.35 + light);
            }
            else
            {
                vec3 stone = mix(vec3(0.45, 0.60, 0.84), vec3(1.0, 0.76, 0.51), fract(body.x * 0.618));
                rgb = stone * (0.24 + light) * (0.55 + noise(6.0 * p + body.x));
                rgb += vec3(0.32, 0.56, 0.89) * rim;
            }
            color = vec4(rgb, 1);
        }
        """;

    internal const string NoiseSource = """
        float hash(vec3 p)
        {
            p = fract(p * vec3(0.1031, 0.1030, 0.0973));
            p += dot(p, p.yzx + 33.33);
            return fract((p.x + p.y) * p.z);
        }

        float noise(vec3 p)
        {
            vec3 c = floor(p), f = fract(p);
            f = f * f * (3.0 - 2.0 * f);
            vec3 a = vec3(1, 0, 0), b = a.zxy, d = a.yzx;
            return mix(mix(mix(hash(c), hash(c+a), f.x), mix(hash(c+b), hash(c+a+b), f.x), f.y),
                       mix(mix(hash(c+d), hash(c+a+d), f.x), mix(hash(c+b+d), hash(c+a+b+d), f.x), f.y), f.z);
        }

        float terrain(vec3 p)
        {
            float h = 0.0;
            float weight = 0.51;
            for (int i = 0; i < 6; i++)
            {
                h += weight * noise(p);
                p = p.yzx * 2.07 + 13.2;
                weight *= 0.5;
            }
            return h;
        }
        """;

    private readonly PlanetDescent _descent = new(window);
    private const int Bodies = 109;
    private static readonly int[] Segments = [96, 40, 16];
    private readonly PerspectiveCamera _camera = new(48, 0.02f, 300);
    private readonly Matrix4x4[] _models = CreateModels();
    private readonly int[] _history = new int[Bodies];
    private readonly List<Mesh> _meshes = [];
    private readonly MeshInstance[][] _batches = Segments.Select(_ => new MeshInstance[Bodies]).ToArray();
    private MeshLodGroup? _group;
    private ShaderProgram? _program;

    public bool Active { get; set; }
    public bool Automatic { get; set; } = true;
    public bool ShowLevels { get; set; }

    private static Matrix4x4[] CreateModels()
    {
        var models = new Matrix4x4[Bodies];
        models[0] = Matrix4x4.Identity;
        for (int i = 1; i < Bodies; i++)
        {
            float angle = i * 2.399963f;
            float radius = 1.64f + (i * 43 % 101) * 0.008f;
            float size = 0.014f + (i * 73 % 97) * 0.00052f;
            models[i] = Matrix4x4.CreateScale(size) * Matrix4x4.CreateTranslation(
                radius * MathF.Cos(angle), 0.065f * MathF.Sin(i * 4.1f), radius * MathF.Sin(angle));
        }
        return models;
    }

    private Mesh CreateSphere(int slices)
    {
        int stacks = slices / 2;
        var vertices = new List<MeshVertex>();
        var indices = new List<uint>();
        vertices.Add(new(Vector3.UnitY, Vector3.One));
        for (int row = 1; row < stacks; row++)
        {
            float latitude = MathF.PI * row / stacks;
            for (int col = 0; col < slices; col++)
            {
                float angle = MathF.Tau * col / slices;
                var point = new Vector3(MathF.Sin(latitude) * MathF.Cos(angle), MathF.Cos(latitude),
                    MathF.Sin(latitude) * MathF.Sin(angle));
                vertices.Add(new(point, Vector3.One));
            }
        }
        uint bottom = (uint)vertices.Count;
        vertices.Add(new(-Vector3.UnitY, Vector3.One));

        uint Index(int row, int col) => row == 0 ? 0 : row == stacks ? bottom
            : (uint)(1 + (row - 1) * slices + col % slices);
        for (int row = 0; row < stacks; row++)
        {
            for (int col = 0; col < slices; col++)
            {
                uint a = Index(row, col), b = Index(row, col + 1);
                uint c = Index(row + 1, col), d = Index(row + 1, col + 1);
                if (row > 0)
                    indices.AddRange([a, b, c]);
                if (row < stacks - 1)
                    indices.AddRange([b, d, c]);
            }
        }
        return window.CreateMesh(vertices.ToArray(), indices.ToArray());
    }

    public void Reset() => Array.Fill(_history, -1);

    public void Draw(Vector3 eye, int width, int height, float travel)
    {
        if (travel > 0)
        {
            _descent.Draw(eye, width, height, travel);
            return;
        }

        if (_group == null)
        {
            _program = window.CreateShaderProgram(VertexSource, FragmentSource);
            foreach (int slices in Segments)
                _meshes.Add(CreateSphere(slices));
            _group = new MeshLodGroup(new LodSelector([340, 70]), _meshes.ToArray());
            Reset();
        }

        float distance = 1.19f + 2.36f * MathF.Exp((eye.Length() - 5.6f) * 0.67f);
        _camera.LookAt(Vector3.Normalize(eye) * distance, Vector3.Zero, Vector3.UnitY);
        var projection = _camera.GetProjection((float)width / height);
        var viewProjection = _camera.View * projection;
        _program!.SetMatrix4("projection", projection);
        _program.SetMatrix4("view", _camera.View);
        _program.SetFloat("showLevels", ShowLevels ? 1 : 0);

        Span<int> counts = stackalloc int[_group.Count];
        counts.Clear();
        int submitted = 0, draws = 0, triangles = 0;
        for (int i = 0; i < Bodies; i++)
        {
            int level = _group.Select(_models[i] * viewProjection, width, height, _history[i]);
            _history[i] = level;
            if (level < 0)
                continue;
            if (!Automatic)
                level = 0;

            _batches[level][counts[level]++] = new MeshInstance(_models[i], new Vector4(i, level, 0, 0));
            submitted++;
        }

        for (int level = 0; level < counts.Length; level++)
        {
            if (counts[level] == 0)
                continue;
            var mesh = _group[level];
            mesh.DrawInstanced(_batches[level], counts[level]);
            triangles += mesh.TriangleCount * counts[level];
            draws++;
        }
        window.InstanceCounts = (submitted, Bodies);
        window.DrawCounts = (draws, submitted);
        window.TriangleCounts = (triangles, submitted * _group[0].TriangleCount);
    }

    public void Shutdown()
    {
        _descent.Shutdown();
        foreach (var mesh in _meshes)
            mesh.Dispose();
        _program?.Dispose();
    }
}
