using System.Numerics;

namespace Divine.Engine.Physics;

/// <summary>A touching or penetrating point sampled before the solver corrects the bodies.</summary>
/// <param name="BodyA">First body of the pair. The order stays fixed for the pair's lifetime.</param>
/// <param name="BodyB">Second body of the pair.</param>
/// <param name="Position">World-space contact position.</param>
/// <param name="Normal">World-space surface normal pointing from BodyA toward BodyB.</param>
/// <param name="PenetrationDepth">Overlap in world units. Zero means touching.</param>
public readonly record struct PhysicsContact(
    RigidBody BodyA, RigidBody BodyB, Vector3 Position, Vector3 Normal, float PenetrationDepth);

/// <summary>How a pair's contact changed relative to the preceding step.</summary>
public enum ContactPhase
{
    Began,
    Persisted,
    Ended
}

/// <summary>One event per body pair. Ended carries the previous step's deepest contact.</summary>
public readonly record struct ContactEvent(ContactPhase Phase, PhysicsContact Contact);
