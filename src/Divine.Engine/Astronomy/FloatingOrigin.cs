using System.Numerics;

namespace Divine.Engine.Astronomy;

/// <summary>A change of local coordinates. World positions, directions and velocities stay fixed.</summary>
public readonly record struct OriginShift
{
    public WorldPosition Previous { get; }
    public WorldPosition Current { get; }

    /// <summary>The new origin relative to the old one, in metres. Subtract this from old local positions.</summary>
    public Vector3d Displacement { get; }

    internal OriginShift(WorldPosition previous, WorldPosition current)
    {
        Previous = previous;
        Current = current;
        Displacement = current - previous;
    }

    /// <summary>Translate a cached local point without a round trip through absolute coordinates.</summary>
    public Vector3 Rebase(Vector3 local) => (new Vector3d(local) - Displacement).ToVector3();
}

/// <summary>
/// A movable reference for one local scene. Follow a focus once between updates on the owning thread.
/// Rebuild local coordinates from world positions or apply the returned shift once to cached points.
/// </summary>
public sealed class FloatingOrigin
{
    public WorldPosition Position { get; private set; }
    public double ShiftDistance { get; }
    public long ShiftCount { get; private set; }

    /// <param name="shiftDistance">Positive, finite radius in metres.</param>
    /// <param name="initialPosition">Initial world reference. Defaults to the world origin.</param>
    public FloatingOrigin(double shiftDistance, WorldPosition initialPosition = default)
    {
        if (!double.IsFinite(shiftDistance) || shiftDistance <= 0)
            throw new ArgumentOutOfRangeException(nameof(shiftDistance));
        ShiftDistance = shiftDistance;
        Position = initialPosition;
    }

    public Vector3 ToLocal(WorldPosition point) => point.ToLocal(Position);

    public WorldPosition ToWorld(Vector3 local) => Position + new Vector3d(local);

    /// <summary>Move directly to the focus at or beyond the radius. Return null while inside.</summary>
    public OriginShift? Follow(WorldPosition focus) =>
        Position.DistanceTo(focus) >= ShiftDistance ? Recenter(focus) : null;

    /// <summary>Change the reference immediately, or return null if it is already there.</summary>
    public OriginShift? Recenter(WorldPosition position)
    {
        if (position == Position)
            return null;

        var shift = new OriginShift(Position, position);
        ShiftCount = checked(ShiftCount + 1);
        Position = position;
        return shift;
    }
}
