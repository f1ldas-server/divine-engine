using System.Numerics;

namespace Divine.Engine.Physics;

[Flags]
public enum PhysicsDebugLayer
{
    None = 0,
    Dynamic = 1,
    Kinematic = 2,
    Sleeping = 4,
    Velocity = 8,
    Constraint = 16,
    Contact = 32,
    Bodies = Dynamic | Kinematic | Sleeping,
    All = Bodies | Velocity | Constraint | Contact
}

/// <summary>A world-space segment with no references to live simulation state.</summary>
public readonly record struct PhysicsDebugLine(Vector3 Start, Vector3 End, PhysicsDebugLayer Layer);

public sealed partial class PhysicsWorld
{
    /// <summary>
    /// Replace the caller's buffer with the requested debug lines on the simulation thread.
    /// Velocities show 0.1 seconds of travel. Joint lines connect centers. Contact normals have unit length.
    /// </summary>
    public void CollectDebugLines(List<PhysicsDebugLine> lines, PhysicsDebugLayer layers = PhysicsDebugLayer.All)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        ArgumentNullException.ThrowIfNull(lines);
        lines.Clear();

        if ((layers & (PhysicsDebugLayer.Bodies | PhysicsDebugLayer.Velocity)) != 0)
        {
            foreach (var body in _bodies.Values)
            {
                var layer = body.IsKinematic ? PhysicsDebugLayer.Kinematic
                    : body.IsSleeping ? PhysicsDebugLayer.Sleeping : PhysicsDebugLayer.Dynamic;
                if ((layers & layer) != 0)
                    DrawBody(lines, body, layer);
                if ((layers & PhysicsDebugLayer.Velocity) != 0 && body.LinearVelocity != Vector3.Zero)
                    lines.Add(new(body.Position, body.Position + 0.1f * body.LinearVelocity, PhysicsDebugLayer.Velocity));
            }
        }

        if ((layers & PhysicsDebugLayer.Constraint) != 0)
        {
            foreach (var (body, joints) in _connections)
                foreach (var joint in joints)
                    if (joint.BodyA == body) // Each joint is indexed by both endpoints.
                        lines.Add(new(body.Position, joint.BodyB.Position, PhysicsDebugLayer.Constraint));
        }

        if ((layers & PhysicsDebugLayer.Contact) != 0)
        {
            foreach (var point in Contacts)
                if (point.BodyA.IsAlive && point.BodyB.IsAlive)
                    lines.Add(new(point.Position, point.Position + point.Normal, PhysicsDebugLayer.Contact));
        }
    }

    private static void DrawBody(List<PhysicsDebugLine> lines, RigidBody body, PhysicsDebugLayer layer)
    {
        var center = body.Position;
        var rotation = body.Orientation;
        var x = Vector3.Transform(Vector3.UnitX, rotation);
        var y = Vector3.Transform(Vector3.UnitY, rotation);
        var z = Vector3.Transform(Vector3.UnitZ, rotation);

        void Line(Vector3 a, Vector3 b) => lines.Add(new(center + a, center + b, layer));

        void Arc(Vector3 origin, Vector3 u, Vector3 v, int segments = 32)
        {
            var previous = origin + u;
            for (int i = 1; i <= segments; i++)
            {
                var (sin, cos) = MathF.SinCos(i * (MathF.Tau / 32));
                var next = origin + cos * u + sin * v;
                Line(previous, next);
                previous = next;
            }
        }

        void Sides(Vector3 half, Vector3 radius)
        {
            Line(half + radius, -half + radius);
            Line(half - radius, -half - radius);
        }

        void RoundEnds(float radius, float height, bool rounded)
        {
            var half = y * (height / 2);
            Arc(half, x * radius, z * radius);
            Arc(-half, x * radius, z * radius);
            Sides(half, x * radius);
            Sides(half, z * radius);
            if (rounded)
            {
                Arc(half, x * radius, y * radius, 16);
                Arc(half, z * radius, y * radius, 16);
                Arc(-half, x * radius, -y * radius, 16);
                Arc(-half, z * radius, -y * radius, 16);
            }
        }

        switch (body.Shape)
        {
            case BoxShape box:
                var a = x * (box.Width / 2);
                var b = y * (box.Height / 2);
                var c = z * (box.Depth / 2);
                Sides(a, b + c);
                Sides(a, b - c);
                Sides(b, a + c);
                Sides(b, a - c);
                Sides(c, a + b);
                Sides(c, a - b);
                break;
            case SphereShape sphere:
                Arc(default, x * sphere.Radius, y * sphere.Radius);
                Arc(default, y * sphere.Radius, z * sphere.Radius);
                Arc(default, z * sphere.Radius, x * sphere.Radius);
                break;
            case CylinderShape cylinder:
                RoundEnds(cylinder.Radius, cylinder.Height, false);
                break;
            case CapsuleShape capsule:
                RoundEnds(capsule.Radius, capsule.SegmentLength, true);
                break;
            case null:
                Line(-0.1f * x, 0.1f * x);
                Line(-0.1f * y, 0.1f * y);
                Line(-0.1f * z, 0.1f * z);
                break;
        }
    }
}
