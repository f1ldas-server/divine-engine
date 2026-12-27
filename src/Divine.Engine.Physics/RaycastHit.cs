using System.Numerics;
using BepuPhysics;
using BepuPhysics.Collidables;
using BepuPhysics.Trees;

namespace Divine.Engine.Physics;

/// <summary>A ray intersection at the time of the query.</summary>
/// <param name="Body">The shaped body hit by the ray.</param>
/// <param name="Distance">Distance from the origin in world units.</param>
/// <param name="Position">World-space intersection position.</param>
/// <param name="Normal">Outward world-space normal, or zero for a hit at the origin.</param>
public readonly record struct RaycastHit(RigidBody Body, float Distance, Vector3 Position, Vector3 Normal);

internal struct RaycastHandler(IReadOnlyDictionary<BodyHandle, RigidBody> bodies, RigidBody? ignore,
    bool collectAll) : IRayHitHandler
{
    private List<RaycastHit>? _hits;
    public RaycastHit Closest { get; private set; }

    public bool AllowTest(CollidableReference collidable) =>
        ignore is null || bodies[collidable.BodyHandle] != ignore;

    public bool AllowTest(CollidableReference collidable, int childIndex) => AllowTest(collidable);

    public void OnRayHit(in RayData ray, ref float maximumT, float t, in Vector3 normal,
        CollidableReference collidable, int childIndex)
    {
        if (!(t >= 0 && t <= maximumT))
            return;

        var hit = new RaycastHit(bodies[collidable.BodyHandle], t, ray.Origin + ray.Direction * t,
            t == 0 ? Vector3.Zero : normal);
        if (collectAll)
        {
            (_hits ??= []).Add(hit);
        }
        else if (Closest.Body is null || Compare(hit, Closest) < 0)
        {
            Closest = hit;
            maximumT = t;
        }
    }

    public readonly RaycastHit[] SortedHits()
    {
        if (_hits is null)
            return [];
        _hits.Sort(Compare);
        return _hits.ToArray();
    }

    private static int Compare(RaycastHit a, RaycastHit b)
    {
        int distance = a.Distance.CompareTo(b.Distance);
        return distance != 0 ? distance : a.Body.Handle.Value.CompareTo(b.Body.Handle.Value);
    }
}
