using System.Numerics;
using Divine.Engine.Desktop;
using Divine.Engine.Desktop.Rendering;
using Divine.Engine.Physics;

// The sample draws both the wireframe and its legend with a single instanced quad.
internal sealed class PhysicsView : IDisposable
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

    private const int White = 0xEBF4FF, Muted = 0x93ABC4, Grid = 0x253951;
    private const int Dynamic = 0x53E6CC, Kinematic = 0x779AFF, Sleeping = 0x758396;
    private const int Joint = 0xFFBD5C, Contact = 0xFF637E, Velocity = 0xDCF978;

    private readonly ShaderProgram _shader;
    private readonly Mesh _quad;
    private readonly List<PhysicsDebugLine> _lines = [];
    private MeshInstance[] _strokes = new MeshInstance[4096];
    private int _count;

    public PhysicsView(WindowApplication window)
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

    private void Stroke(Vector2 start, Vector2 end, int color, float width)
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

    public void Draw(PhysicsWorld world, PhysicsDebugLayer layers, bool paused, float yaw, int width, int height)
    {
        _count = 0;
        var camera = Matrix4x4.CreateRotationY(-yaw) * Matrix4x4.CreateRotationX(0.26f);
        // Fit the projected floor and the tallest objects between the two legend strips.
        float top = 6.6f * camera.M22 + 6.2f * MathF.Abs(camera.M12) + 1.2f * MathF.Abs(camera.M32);
        float bottom = 0.4f * camera.M22 + 7.5f * MathF.Abs(camera.M12) + 2.5f * MathF.Abs(camera.M32);
        float scale = MathF.Min(68, 530 / (top + bottom));
        Vector2 Project(Vector3 point)
        {
            var p = Vector3.Transform(point, camera);
            return new Vector2(640 + scale * p.X, 376 + scale * ((top - bottom) / 2 - p.Y));
        }

        for (int x = -7; x <= 7; x++)
            Stroke(Project(new(x, 0, -2.5f)), Project(new(x, 0, 2.5f)), Grid, 1.5f);
        for (int z = -2; z <= 2; z++)
            Stroke(Project(new(-7.5f, 0, z)), Project(new(7.5f, 0, z)), Grid, 1.5f);

        world.CollectDebugLines(_lines, layers);
        foreach (var line in _lines)
        {
            var a = Project(line.Start);
            var b = Project(line.End);
            int color = line.Layer switch
            {
                PhysicsDebugLayer.Dynamic => Dynamic,
                PhysicsDebugLayer.Kinematic => Kinematic,
                PhysicsDebugLayer.Sleeping => Sleeping,
                PhysicsDebugLayer.Velocity => Velocity,
                PhysicsDebugLayer.Constraint => Joint,
                _ => Contact
            };
            bool vector = line.Layer is PhysicsDebugLayer.Contact or PhysicsDebugLayer.Velocity;
            Stroke(a, b, color, vector || line.Layer == PhysicsDebugLayer.Constraint ? 3 : 2);
            if (line.Layer == PhysicsDebugLayer.Contact)
                Stroke(a - new Vector2(5, 0), a + new Vector2(5, 0), color, 10);
            if (vector && Vector2.DistanceSquared(a, b) > 100)
            {
                var dir = Vector2.Normalize(b - a);
                var wing = new Vector2(-dir.Y, dir.X) * 5;
                Stroke(b, b - 9 * dir + wing, color, 3);
                Stroke(b, b - 9 * dir - wing, color, 3);
            }
        }

        Stroke(new(0, 48), new(1280, 48), 0x101E31, 96);
        Stroke(new(40, 96), new(1240, 96), Grid, 2);
        Text(40, 22, "PHYSICS", White, 3);
        Text(198, 26, paused ? "PAUSED" : "LIVE", paused ? Joint : Dynamic);
        Text(404, 26, $"STEP {world.StepCount:D6}", White);
        Text(638, 26, $"BODIES {world.BodyCount}", White);
        Text(835, 26, $"JOINTS {world.ConstraintCount}", White);
        Text(1032, 26, $"CONTACTS {world.Contacts.Count}", White);

        Text(40, 64, "DYNAMIC", Dynamic);
        Text(198, 64, "KINEMATIC", Kinematic);
        Text(404, 64, "ASLEEP", Sleeping);
        Text(638, 64, "V  VELOCITY", layers.HasFlag(PhysicsDebugLayer.Velocity) ? Velocity : Grid);
        Text(835, 64, "J  JOINTS", layers.HasFlag(PhysicsDebugLayer.Constraint) ? Joint : Grid);
        Text(1032, 64, "C  NORMALS", layers.HasFlag(PhysicsDebugLayer.Contact) ? Contact : Grid);

        Stroke(new(40, 656), new(1240, 656), Grid, 2);
        Text(40, 682, paused ? "SPACE  PLAY" : "SPACE  PAUSE", White);
        Text(296, 682, "N  STEP", Muted);
        Text(484, 682, "R  RESET", Muted);
        Text(694, 682, "LEFT RIGHT  ORBIT", Muted);
        Text(1110, 682, "F3  EXIT", Muted);
        _shader.SetFloat("aspect", (float)width / height * 720 / 1280);
        _quad.DrawInstanced(_strokes, _count);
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

    private void Text(int x, int y, string text, int color, int size = 2)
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
