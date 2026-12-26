using Divine.Engine.Desktop;
using Divine.Engine.Desktop.Rendering;
using OpenTK.Graphics.OpenGL4;

internal sealed class TriangleRenderer(WindowApplication window)
{
    private const string VertexSource = """
        #version 330 core
        uniform float aspect;
        out vec3 tint;

        const vec2 positions[3] = vec2[3](
            vec2(0.0, 0.72), vec2(-0.62354, -0.36), vec2(0.62354, -0.36)
        );
        const vec3 colors[3] = vec3[3](
            vec3(47, 225, 245), vec3(69, 83, 255), vec3(242, 87, 234)
        );

        void main()
        {
            vec2 scale = min(vec2(1.0), vec2(1.0 / aspect, aspect));
            gl_Position = vec4(positions[gl_VertexID] * scale, 0.0, 1.0);
            tint = colors[gl_VertexID] / 255.0;
        }
        """;

    private const string FragmentSource = """
        #version 330 core
        in vec3 tint;
        out vec4 color;

        void main()
        {
            color = vec4(tint, 1.0);
        }
        """;

    private ShaderProgram? _program;
    private int _vertexArray;

    public void Initialize()
    {
        _program = window.CreateShaderProgram(VertexSource, FragmentSource);
        // A core profile requires a bound array even when gl_VertexID supplies every vertex.
        _vertexArray = GL.GenVertexArray();
    }

    public void Draw(int width, int height)
    {
        _program!.SetFloat("aspect", (float)width / height);
        GL.BindVertexArray(_vertexArray);
        GL.DrawArrays(PrimitiveType.Triangles, 0, 3);
    }

    public void Shutdown()
    {
        if (_vertexArray != 0)
            GL.DeleteVertexArray(_vertexArray);
        _program?.Dispose();
    }
}
