using BepuPhysics;
using BepuPhysics.Collidables;

namespace Divine.Engine.Physics;

/// <summary>Immutable geometry centered on a body's origin. Reusable across bodies and worlds.</summary>
public abstract class CollisionShape
{
    private protected CollisionShape() { }

    internal abstract TypedIndex Register(Shapes shapes);
    internal abstract BodyInertia ComputeInertia(float mass);

    private protected static float Dimension(float value, string name)
    {
        // Squared lengths are used for bounds and inertia calculations.
        if (value <= 0 || !float.IsNormal(value * value))
            throw new ArgumentOutOfRangeException(name);
        return value;
    }
}

public sealed class SphereShape(float radius) : CollisionShape
{
    public float Radius { get; } = Dimension(radius, nameof(radius));

    internal override TypedIndex Register(Shapes shapes) => shapes.Add(new Sphere(Radius));
    internal override BodyInertia ComputeInertia(float mass) => new Sphere(Radius).ComputeInertia(mass);
}

/// <summary>Full side lengths along the local X, Y and Z axes.</summary>
public sealed class BoxShape(float width, float height, float depth) : CollisionShape
{
    public float Width { get; } = Dimension(width, nameof(width));
    public float Height { get; } = Dimension(height, nameof(height));
    public float Depth { get; } = Dimension(depth, nameof(depth));

    private Box Geometry => new(Width, Height, Depth);
    internal override TypedIndex Register(Shapes shapes) => shapes.Add(Geometry);
    internal override BodyInertia ComputeInertia(float mass) => Geometry.ComputeInertia(mass);
}

/// <summary>The segment runs along local Y. The two rounded ends add two radii to the total height.</summary>
public sealed class CapsuleShape(float radius, float segmentLength) : CollisionShape
{
    public float Radius { get; } = Dimension(radius, nameof(radius));
    public float SegmentLength { get; } = Dimension(segmentLength, nameof(segmentLength));

    private Capsule Geometry => new(Radius, SegmentLength);
    internal override TypedIndex Register(Shapes shapes) => shapes.Add(Geometry);
    internal override BodyInertia ComputeInertia(float mass) => Geometry.ComputeInertia(mass);
}

/// <summary>A cylinder with its full height along local Y.</summary>
public sealed class CylinderShape(float radius, float height) : CollisionShape
{
    public float Radius { get; } = Dimension(radius, nameof(radius));
    public float Height { get; } = Dimension(height, nameof(height));

    private Cylinder Geometry => new(Radius, Height);
    internal override TypedIndex Register(Shapes shapes) => shapes.Add(Geometry);
    internal override BodyInertia ComputeInertia(float mass) => Geometry.ComputeInertia(mass);
}
