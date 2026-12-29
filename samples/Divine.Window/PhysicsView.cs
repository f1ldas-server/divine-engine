using System.Numerics;
using Divine.Engine.Desktop;
using Divine.Engine.Physics;

internal sealed class PhysicsView(WindowApplication window) : IDisposable
{
    private const int White = 0xEBF4FF, Muted = 0x93ABC4, Grid = 0x253951;
    private const int Dynamic = 0x53E6CC, Kinematic = 0x779AFF, Sleeping = 0x758396;
    private const int Joint = 0xFFBD5C, Contact = 0xFF637E, Velocity = 0xDCF978;

    private readonly SampleCanvas _canvas = new(window);
    private readonly List<PhysicsDebugLine> _lines = [];

    public void Draw(PhysicsWorld world, PhysicsDebugLayer layers, bool paused, float yaw, int width, int height)
    {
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
            _canvas.Stroke(Project(new(x, 0, -2.5f)), Project(new(x, 0, 2.5f)), Grid, 1.5f);
        for (int z = -2; z <= 2; z++)
            _canvas.Stroke(Project(new(-7.5f, 0, z)), Project(new(7.5f, 0, z)), Grid, 1.5f);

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
            _canvas.Stroke(a, b, color, vector || line.Layer == PhysicsDebugLayer.Constraint ? 3 : 2);
            if (line.Layer == PhysicsDebugLayer.Contact)
                _canvas.Stroke(a - new Vector2(5, 0), a + new Vector2(5, 0), color, 10);
            if (vector && Vector2.DistanceSquared(a, b) > 100)
            {
                var dir = Vector2.Normalize(b - a);
                var wing = new Vector2(-dir.Y, dir.X) * 5;
                _canvas.Stroke(b, b - 9 * dir + wing, color, 3);
                _canvas.Stroke(b, b - 9 * dir - wing, color, 3);
            }
        }

        _canvas.Stroke(new(0, 48), new(1280, 48), 0x101E31, 96);
        _canvas.Stroke(new(40, 96), new(1240, 96), Grid, 2);
        _canvas.Text(40, 22, "PHYSICS", White, 3);
        _canvas.Text(198, 26, paused ? "PAUSED" : "LIVE", paused ? Joint : Dynamic);
        _canvas.Text(404, 26, $"STEP {world.StepCount:D6}", White);
        _canvas.Text(638, 26, $"BODIES {world.BodyCount}", White);
        _canvas.Text(835, 26, $"JOINTS {world.ConstraintCount}", White);
        _canvas.Text(1032, 26, $"CONTACTS {world.Contacts.Count}", White);

        _canvas.Text(40, 64, "DYNAMIC", Dynamic);
        _canvas.Text(198, 64, "KINEMATIC", Kinematic);
        _canvas.Text(404, 64, "ASLEEP", Sleeping);
        _canvas.Text(638, 64, "V  VELOCITY", layers.HasFlag(PhysicsDebugLayer.Velocity) ? Velocity : Grid);
        _canvas.Text(835, 64, "J  JOINTS", layers.HasFlag(PhysicsDebugLayer.Constraint) ? Joint : Grid);
        _canvas.Text(1032, 64, "C  NORMALS", layers.HasFlag(PhysicsDebugLayer.Contact) ? Contact : Grid);

        _canvas.Stroke(new(40, 656), new(1240, 656), Grid, 2);
        _canvas.Text(40, 682, paused ? "SPACE  PLAY" : "SPACE  PAUSE", White);
        _canvas.Text(296, 682, "N  STEP", Muted);
        _canvas.Text(484, 682, "R  RESET", Muted);
        _canvas.Text(694, 682, "LEFT RIGHT  ORBIT", Muted);
        _canvas.Text(1110, 682, "F3  EXIT", Muted);
        _canvas.Flush(width, height);
    }

    public void Dispose() => _canvas.Dispose();
}
