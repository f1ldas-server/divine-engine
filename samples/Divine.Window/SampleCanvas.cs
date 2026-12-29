using System.Numerics;
using Divine.Engine.Desktop;
using Divine.Engine.Desktop.Rendering;

// A 1280 by 720 logical canvas shared by the sample overlays.
internal sealed class SampleCanvas : IDisposable
{
    private const string Vertex = """
        #version 330 core
        layout(location = 0) in vec3 position;
        layout(location = 4) in mat4 stroke;
        layout(location = 8) in vec4 color;
        uniform float aspect;
        out vec4 tint;
        void main() {
            vec2 p = (stroke * vec4(position, 1)).xy;
            vec2 clip = p / vec2(640, -360) + vec2(-1, 1);
            gl_Position = vec4(clip * min(vec2(1), vec2(1 / aspect, aspect)), 0, 1);
            tint = color;
        }
        """;
    private const string Fragment = """
        #version 330 core
        in vec4 tint;
        out vec4 color;
        void main() { color = tint; }
        """;

    private readonly ShaderProgram _shader;
    private readonly Mesh _quad;
    private MeshInstance[] _strokes = new MeshInstance[4096];
    private int _count;

    public SampleCanvas(WindowApplication window)
    {
        _shader = window.CreateShaderProgram(Vertex, Fragment);
        try
        {
            _quad = window.CreateMesh(
            [
                new(new Vector3(0, -0.5f, 0), default), new(new Vector3(1, -0.5f, 0), default),
                new(new Vector3(1, 0.5f, 0), default), new(new Vector3(0, 0.5f, 0), default)
            ], [0, 1, 2, 0, 2, 3]);
        }
        catch
        {
            _shader.Dispose();
            throw;
        }
    }

    public void Stroke(Vector2 start, Vector2 end, int color, float width)
    {
        var d = end - start;
        if (d.LengthSquared() < 0.0001f)
            return;
        var normal = new Vector2(-d.Y, d.X) * (width / d.Length());
        var matrix = new Matrix4x4(d.X, d.Y, 0, 0, normal.X, normal.Y, 0, 0,
            0, 0, 1, 0, start.X, start.Y, 0, 1);
        var tint = new Vector4(color >> 16, (color >> 8) & 255, color & 255, 255) / 255;
        if (_count == _strokes.Length)
            Array.Resize(ref _strokes, _count * 2);
        _strokes[_count++] = new(matrix, tint);
    }

    public void Flush(int width, int height)
    {
        _shader.SetFloat("aspect", (float)width / height * 720 / 1280);
        _quad.DrawInstanced(_strokes, _count);
        _count = 0;
    }

    // Five columns per glyph, low bit at the top. Only the sample's uppercase labels and digits are needed.
    private const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
    private static readonly byte[] Columns =
    [
        126,9,9,9,126, 127,73,73,73,54, 62,65,65,65,34, 127,65,65,34,28,
        127,73,73,73,65, 127,9,9,9,1, 62,65,73,73,122, 127,8,8,8,127,
        65,65,127,65,65, 32,64,65,63,1, 127,8,20,34,65, 127,64,64,64,64,
        127,2,12,2,127, 127,4,8,16,127, 62,65,65,65,62, 127,9,9,9,6,
        62,65,81,33,94, 127,9,25,41,70, 38,73,73,73,50, 1,1,127,1,1,
        63,64,64,64,63, 31,32,64,32,31, 127,32,24,32,127, 99,20,8,20,99,
        3,4,120,4,3, 97,81,73,69,67, 62,81,73,69,62, 0,66,127,64,0,
        98,81,73,73,70, 34,65,73,73,54, 24,20,18,127,16, 39,69,69,69,57,
        62,73,73,73,50, 1,113,9,5,3, 54,73,73,73,54, 38,73,73,73,62
    ];

    public void Text(int x, int y, string text, int color, int size = 2)
    {
        foreach (char letter in text)
        {
            int glyph = Alphabet.IndexOf(letter);
            if (glyph >= 0)
                for (int col = 0; col < 5; col++)
                {
                    int bits = Columns[5 * glyph + col];
                    for (int row = 0; row < 7; row++)
                    {
                        if ((bits & (1 << row)) == 0) continue;
                        var p = new Vector2(x + (col + 0.5f) * size, y + row * size);
                        Stroke(p, p + new Vector2(0, size), color, size);
                    }
                }
            x += size * 6;
        }
    }

    public void Dispose()
    {
        _quad.Dispose();
        _shader.Dispose();
    }
}
