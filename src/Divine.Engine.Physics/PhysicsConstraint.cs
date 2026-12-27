using BepuPhysics;

namespace Divine.Engine.Physics;

/// <summary>The motion a two-body constraint controls.</summary>
public enum ConstraintKind
{
    Distance,
    DistanceLimit,
    BallSocket,
    Hinge,
    Weld
}

/// <summary>A joint owned by the world that created it. Removing either body also removes the joint.</summary>
public sealed class PhysicsConstraint
{
    internal PhysicsConstraint(ConstraintKind kind, RigidBody bodyA, RigidBody bodyB, ConstraintHandle handle)
    {
        Kind = kind;
        BodyA = bodyA;
        BodyB = bodyB;
        Handle = handle;
    }

    internal ConstraintHandle Handle { get; }
    internal bool Removed { get; set; }

    public ConstraintKind Kind { get; }
    public RigidBody BodyA { get; }
    public RigidBody BodyB { get; }
    public bool IsAlive => !Removed && BodyA.IsAlive && BodyB.IsAlive;
}
