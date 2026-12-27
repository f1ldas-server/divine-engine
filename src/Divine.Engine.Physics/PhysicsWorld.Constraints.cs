using System.Numerics;
using BepuPhysics.Constraints;

namespace Divine.Engine.Physics;

public sealed partial class PhysicsWorld
{
    private readonly Dictionary<RigidBody, HashSet<PhysicsConstraint>> _connections = [];

    /// <summary>Number of live user-created joints. Solver contacts are excluded.</summary>
    public int ConstraintCount { get; private set; }

    // Keep at least four simulation steps per spring period when the host uses a large time step.
    private SpringSettings JointSpring => new(MathF.Min(30f, 0.25f / (float)StepDuration.TotalSeconds), 1f);

    /// <summary>Maintain a positive distance between the body centers while allowing rotation.</summary>
    public PhysicsConstraint CreateDistanceConstraint(RigidBody bodyA, RigidBody bodyB, float distance)
    {
        ValidatePair(bodyA, bodyB);
        if (!(distance > 0) || !float.IsFinite(distance))
            throw new ArgumentOutOfRangeException(nameof(distance));

        var servo = new DistanceServo(Vector3.Zero, Vector3.Zero, distance, JointSpring, ServoSettings.Default);
        return Connect(bodyA, bodyB, ConstraintKind.Distance, servo);
    }

    /// <summary>Allow free movement between two center distances. Use zero minimum for a tether.</summary>
    public PhysicsConstraint CreateDistanceLimit(RigidBody bodyA, RigidBody bodyB, float minimum, float maximum)
    {
        ValidatePair(bodyA, bodyB);
        if (minimum < 0 || !float.IsFinite(minimum))
            throw new ArgumentOutOfRangeException(nameof(minimum));
        if (!(maximum > minimum) || !float.IsFinite(maximum))
            throw new ArgumentOutOfRangeException(nameof(maximum));

        var limit = new DistanceLimit(Vector3.Zero, Vector3.Zero, minimum, maximum, JointSpring);
        return Connect(bodyA, bodyB, ConstraintKind.DistanceLimit, limit);
    }

    /// <summary>Join the bodies at a world-space anchor, allowing free relative rotation.</summary>
    public PhysicsConstraint CreateBallSocket(RigidBody bodyA, RigidBody bodyB, Vector3 anchor)
    {
        ValidatePair(bodyA, bodyB);
        var socket = new BallSocket
        {
            LocalOffsetA = LocalOffset(bodyA, anchor),
            LocalOffsetB = LocalOffset(bodyB, anchor),
            SpringSettings = JointSpring
        };
        return Connect(bodyA, bodyB, ConstraintKind.BallSocket, socket);
    }

    /// <summary>Join the bodies at a world-space anchor and allow rotation about one world-space axis.</summary>
    public PhysicsConstraint CreateHinge(RigidBody bodyA, RigidBody bodyB, Vector3 anchor, Vector3 axis)
    {
        ValidatePair(bodyA, bodyB);
        var unit = NormalizeDirection(axis, nameof(axis));
        var hinge = new Hinge
        {
            LocalOffsetA = LocalOffset(bodyA, anchor),
            LocalOffsetB = LocalOffset(bodyB, anchor),
            LocalHingeAxisA = Vector3.Transform(unit, Quaternion.Conjugate(bodyA.Orientation)),
            LocalHingeAxisB = Vector3.Transform(unit, Quaternion.Conjugate(bodyB.Orientation)),
            SpringSettings = JointSpring
        };
        return Connect(bodyA, bodyB, ConstraintKind.Hinge, hinge);
    }

    /// <summary>Preserve the relative position and orientation at the time of creation.</summary>
    public PhysicsConstraint CreateWeld(RigidBody bodyA, RigidBody bodyB)
    {
        ValidatePair(bodyA, bodyB);
        var weld = new Weld
        {
            LocalOffset = LocalOffset(bodyA, bodyB.Position),
            LocalOrientation = Quaternion.Normalize(Quaternion.Conjugate(bodyA.Orientation) * bodyB.Orientation),
            SpringSettings = JointSpring
        };
        return Connect(bodyA, bodyB, ConstraintKind.Weld, weld);
    }

    private static Vector3 LocalOffset(RigidBody body, Vector3 anchor)
    {
        var offset = Vector3.Transform(anchor - body.Position, Quaternion.Conjugate(body.Orientation));
        RigidBody.ValidateVector(offset, nameof(anchor));
        return offset;
    }

    private void ValidatePair(RigidBody bodyA, RigidBody bodyB)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        ArgumentNullException.ThrowIfNull(bodyA);
        ArgumentNullException.ThrowIfNull(bodyB);
        if (!bodyA.BelongsTo(this))
            throw new ArgumentException("Expected a live body in this world.", nameof(bodyA));
        if (!bodyB.BelongsTo(this))
            throw new ArgumentException("Expected a live body in this world.", nameof(bodyB));
        if (bodyA == bodyB)
            throw new ArgumentException("A joint requires two different bodies.", nameof(bodyB));
        if (bodyA.IsKinematic && bodyB.IsKinematic)
            throw new ArgumentException("At least one body must be dynamic.", nameof(bodyB));
    }

    private PhysicsConstraint Connect<T>(RigidBody bodyA, RigidBody bodyB, ConstraintKind kind, in T description)
        where T : unmanaged, ITwoBodyConstraintDescription<T>
    {
        var handle = Simulation.Solver.Add(bodyA.Handle, bodyB.Handle, description);
        var constraint = new PhysicsConstraint(kind, bodyA, bodyB, handle);
        Attach(bodyA, constraint);
        Attach(bodyB, constraint);
        ConstraintCount++;
        return constraint;
    }

    private void Attach(RigidBody body, PhysicsConstraint constraint)
    {
        if (!_connections.TryGetValue(body, out var attached))
            _connections.Add(body, attached = []);
        attached.Add(constraint);
    }

    /// <summary>Release a joint. Returns false if already removed or owned by another world.</summary>
    public bool RemoveConstraint(PhysicsConstraint constraint)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        ArgumentNullException.ThrowIfNull(constraint);
        if (!constraint.IsAlive || !constraint.BodyA.BelongsTo(this))
            return false;

        Simulation.Solver.Remove(constraint.Handle);
        constraint.Removed = true;
        Detach(constraint.BodyA, constraint);
        Detach(constraint.BodyB, constraint);
        ConstraintCount--;
        return true;
    }

    private void Detach(RigidBody body, PhysicsConstraint constraint)
    {
        var attached = _connections[body];
        attached.Remove(constraint);
        if (attached.Count == 0)
            _connections.Remove(body);
    }

    private void RemoveAttachedConstraints(RigidBody body)
    {
        if (_connections.TryGetValue(body, out var attached))
            foreach (var constraint in attached.ToArray())
                RemoveConstraint(constraint);
    }
}
