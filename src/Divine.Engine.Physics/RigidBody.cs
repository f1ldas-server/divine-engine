using System.Numerics;
using BepuPhysics;

namespace Divine.Engine.Physics;

/// <summary>A body owned by a single physics world. Use it on the world's owning thread.</summary>
public sealed class RigidBody
{
    private PhysicsWorld? _world;
    internal BodyHandle Handle { get; }

    internal RigidBody(PhysicsWorld world, BodyHandle handle, float? mass, Vector3? moments, CollisionShape? shape)
    {
        _world = world;
        Handle = handle;
        Mass = mass;
        PrincipalMomentsOfInertia = moments;
        Shape = shape;
    }

    public bool IsAlive => _world is { IsDisposed: false };
    internal bool BelongsTo(PhysicsWorld world) => _world == world;
    internal bool IsSleeping => IsAlive && !Reference.Awake;
    public bool IsKinematic => Mass is null;

    /// <summary>Translational mass, or null for a kinematic body.</summary>
    public float? Mass { get; }

    /// <summary>Geometry fixed at creation, or null for a shapeless body.</summary>
    public CollisionShape? Shape { get; }

    /// <summary>Moments around the local X, Y and Z axes, or null for a kinematic body.</summary>
    public Vector3? PrincipalMomentsOfInertia { get; }

    /// <summary>Uniform rotational inertia, or null for a kinematic body or unequal moments.</summary>
    public float? MomentOfInertia =>
        PrincipalMomentsOfInertia is { } m && m.X == m.Y && m.Y == m.Z ? m.X : null;

    private BodyReference Reference
    {
        get
        {
            ObjectDisposedException.ThrowIf(!IsAlive, this);
            return _world!.Simulation.Bodies.GetBodyReference(Handle);
        }
    }

    internal bool RemoveFrom(PhysicsWorld world)
    {
        if (_world != world)
            return false;

        var shape = Reference.Collidable.Shape;
        world.Simulation.Bodies.Remove(Handle);
        // Bepu can give the same handle to the next body.
        _world = null;
        if (shape.Exists)
            world.Simulation.Shapes.Remove(shape);
        return true;
    }

    public Vector3 Position
    {
        get => Reference.Pose.Position;
        set
        {
            var body = Reference;
            ValidateVector(value, nameof(value));
            body.Awake = true;
            body.Pose.Position = value;
            body.UpdateBounds();
        }
    }

    /// <summary>World orientation. Assignments are normalized before storage.</summary>
    public Quaternion Orientation
    {
        get => Reference.Pose.Orientation;
        set
        {
            var body = Reference;
            float lengthSquared = value.LengthSquared();
            if (!float.IsNormal(lengthSquared))
                throw new ArgumentOutOfRangeException(nameof(value));
            body.Awake = true;
            body.Pose.Orientation = Quaternion.Normalize(value);
            body.UpdateBounds();
        }
    }

    /// <summary>World-space velocity in distance units per second.</summary>
    public Vector3 LinearVelocity
    {
        get => Reference.Velocity.Linear;
        set
        {
            var body = Reference;
            ValidateVector(value, nameof(value));
            body.Awake = true;
            body.Velocity.Linear = value;
        }
    }

    /// <summary>World-space rotation axis scaled by radians per second.</summary>
    public Vector3 AngularVelocity
    {
        get => Reference.Velocity.Angular;
        set
        {
            var body = Reference;
            ValidateVector(value, nameof(value));
            body.Awake = true;
            body.Velocity.Angular = value;
        }
    }

    /// <summary>Apply a world-space impulse at a dynamic body's center of mass.</summary>
    public void ApplyLinearImpulse(Vector3 impulse) => ApplyImpulse(impulse, angular: false);

    /// <summary>Apply a world-space angular impulse to a dynamic body.</summary>
    public void ApplyAngularImpulse(Vector3 impulse) => ApplyImpulse(impulse, angular: true);

    private void ApplyImpulse(Vector3 impulse, bool angular)
    {
        var body = Reference;
        if (IsKinematic)
            throw new InvalidOperationException("Kinematic bodies are driven by their velocities.");
        ValidateVector(impulse, nameof(impulse));
        body.Awake = true;
        var previous = body.Velocity;
        if (angular)
            body.ApplyAngularImpulse(impulse);
        else
            body.ApplyLinearImpulse(impulse);

        if (!IsFinite(angular ? body.Velocity.Angular : body.Velocity.Linear))
        {
            body.Velocity = previous;
            throw new ArgumentOutOfRangeException(nameof(impulse), "Impulse would overflow the body's velocity.");
        }
    }

    internal static void ValidateVector(Vector3 value, string name)
    {
        if (!IsFinite(value))
            throw new ArgumentOutOfRangeException(name);
    }

    private static bool IsFinite(Vector3 value) =>
        float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z);
}
