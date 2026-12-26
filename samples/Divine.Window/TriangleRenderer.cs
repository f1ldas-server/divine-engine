using Divine.Engine.Desktop;
using Divine.Engine.Desktop.Rendering;
using System.Numerics;

internal sealed class TriangleRenderer(WindowApplication window)
{
    private const string VertexSource = """
        #version 330 core
        layout(location = 0) in vec3 position;
        layout(location = 1) in vec3 vertexColor;
        layout(location = 2) in vec2 texCoord;
        uniform float aspect;
        out vec2 uv;
        out vec3 tint;

        void main()
        {
            vec2 scale = min(vec2(1.0), vec2(1.0 / aspect, aspect));
            gl_Position = vec4(position.xy * scale, position.z, 1.0);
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
        out vec4 color;

        void main()
        {
            color = baseColor * (useBaseTexture > 0.5 ? texture(baseTexture, uv) : vec4(tint, 1.0));
        }
        """;

    private ShaderProgram? _program;
    private Mesh? _triangle;
    private Mesh? _gem;
    private Texture2D? _sunset;
    private readonly Material _plain = new(Vector4.One);
    private Material? _landscape;

    public CameraDemo Camera { get; } = new(window);
    public bool ShowTexture { get; set; }
    public bool ShowGem { get; set; }

    private static MeshVertex Vertex(float x, float y, byte r, byte g, byte b) =>
        new(new Vector3(x, y, 0), new Vector3(r, g, b) / 255f,
            new Vector2(0.5f + x / 1.38f, 0.5f - y / 1.38f));

    internal static Texture2D LoadTexture(WindowApplication window, string name)
    {
        using var image = typeof(TriangleRenderer).Assembly.GetManifestResourceStream($"Divine.Window.{name}.png")
            ?? throw new InvalidOperationException($"The sample texture {name} is missing.");
        return window.LoadTexture2D(image, TextureFilter.Nearest);
    }

    public void Initialize()
    {
        _program = window.CreateShaderProgram(VertexSource, FragmentSource);
        _sunset = LoadTexture(window, "Sunset");
        _landscape = new Material(Vector4.One, _sunset);
        Camera.Initialize(_landscape);

        _triangle = window.CreateMesh(
        [
            Vertex(0, 0.72f, 47, 225, 245),
            Vertex(-0.62354f, -0.36f, 69, 83, 255),
            Vertex(0.62354f, -0.36f, 242, 87, 234)
        ], [0, 1, 2]);

        // Four crown vertices, five along the widest edge and one shared tip.
        _gem = window.CreateMesh(
        [
            Vertex(-0.50f, 0.54f, 79, 205, 255),
            Vertex(-0.18f, 0.54f, 246, 255, 255),
            Vertex( 0.18f, 0.54f, 71, 154, 253),
            Vertex( 0.50f, 0.54f, 205, 177, 255),
            Vertex(-0.80f, 0.19f, 35, 136, 250),
            Vertex(-0.40f, 0.19f, 39, 45, 170),
            Vertex( 0.00f, 0.19f, 121, 251, 255),
            Vertex( 0.40f, 0.19f, 88, 43, 192),
            Vertex( 0.80f, 0.19f, 252, 113, 237),
            Vertex( 0.00f,-0.75f, 141, 54, 255)
        ],
        [
            0, 4, 5,  0, 5, 1,  1, 5, 6,  1, 6, 2,  2, 6, 7,  2, 7, 3,  3, 7, 8,
            4, 9, 5,  5, 9, 6,  6, 9, 7,  7, 9, 8
        ]);
    }

    public void Draw(int width, int height)
    {
        if (Camera.Active)
        {
            Camera.Draw(width, height);
            return;
        }

        _program!.SetFloat("aspect", (float)width / height);
        _program.SetMaterial(ShowTexture ? _landscape! : _plain);
        (ShowGem ? _gem : _triangle)!.Draw();
    }

    public void Shutdown()
    {
        Camera.Shutdown();
        _gem?.Dispose();
        _triangle?.Dispose();
        _sunset?.Dispose();
        _program?.Dispose();
    }
}
