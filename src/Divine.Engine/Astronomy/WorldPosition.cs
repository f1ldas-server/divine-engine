using System.Numerics;
using System.Text.Json.Serialization;

namespace Divine.Engine.Astronomy;

/// <summary>A point in metres measured from a shared world origin. The default value is the origin.</summary>
public readonly record struct WorldPosition
{
    private readonly Vector3d _coordinates;

    public double X => _coordinates.X;
    public double Y => _coordinates.Y;
    public double Z => _coordinates.Z;

    [JsonConstructor]
    public WorldPosition(double x, double y, double z) => _coordinates = new(x, y, z);

    public static WorldPosition operator +(WorldPosition point, Vector3d offset) =>
        new(point.X + offset.X, point.Y + offset.Y, point.Z + offset.Z);

    public static WorldPosition operator -(WorldPosition point, Vector3d offset) => point + -offset;

    public static Vector3d operator -(WorldPosition a, WorldPosition b) => a._coordinates - b._coordinates;

    public double DistanceTo(WorldPosition other) => (this - other).Length();

    /// <summary>Subtract a nearby reference in double precision before rounding to local metres.</summary>
    public Vector3 ToLocal(WorldPosition reference) => (this - reference).ToVector3();
}
