using System.Numerics;
using Divine.Engine.Astronomy;

namespace Divine.Engine.Rendering;

/// <summary>Camera-relative sphere geometry with conservative bounds in normalized device coordinates.</summary>
public readonly record struct ApparentSphere(
    Vector3d Direction, double Distance, double Radius, Vector2 Min, Vector2 Max)
{
    public double AngularRadius => Math.Asin(Radius / Distance);
    public double SurfaceDistance => Distance - Radius;
}

/// <summary>Perspective rays for distant bodies. World positions are in metres, with no local far plane.</summary>
public sealed class AstronomicalCamera
{
    public WorldPosition Position { get; }
    public Vector3d Forward { get; }
    public Vector3d Right { get; }
    public Vector3d Up { get; }
    public double HalfWidth { get; }
    public double HalfHeight { get; }

    public AstronomicalCamera(WorldPosition position, Vector3d forward, Vector3d up,
        double verticalFieldOfViewDegrees, double aspectRatio)
    {
        if (!(verticalFieldOfViewDegrees > 0 && verticalFieldOfViewDegrees < 180))
            throw new ArgumentOutOfRangeException(nameof(verticalFieldOfViewDegrees));
        HalfHeight = Math.Tan(verticalFieldOfViewDegrees * (Math.PI / 360));
        HalfWidth = HalfHeight * aspectRatio;
        if (!float.IsNormal((float)HalfHeight))
            throw new ArgumentOutOfRangeException(nameof(verticalFieldOfViewDegrees));
        if (!(HalfWidth > 0) || !float.IsNormal((float)HalfWidth))
            throw new ArgumentOutOfRangeException(nameof(aspectRatio));
        if (forward == default || up == default)
            throw new ArgumentException("Supply nonzero viewing directions.");

        Position = position;
        Forward = forward.Normalized();
        var right = Vector3d.Cross(Forward, up.Normalized());
        if (right.Length() < 1e-12)
            throw new ArgumentException("Up must not be parallel to the viewing direction.", nameof(up));
        Right = right.Normalized();
        Up = Vector3d.Cross(Right, Forward);
    }

    /// <summary>
    /// Project an opaque sphere for an exterior observer. Skip enclosing bodies and those entirely
    /// outside the view. Bounds may include empty corners, which the fragment shader rejects.
    /// </summary>
    public bool TryProject(WorldPosition center, double radius, out ApparentSphere sphere)
    {
        if (!(radius > 0) || !double.IsFinite(radius))
            throw new ArgumentOutOfRangeException(nameof(radius));
        sphere = default;
        var offset = center - Position;
        double distance = offset.Length();
        if (!double.IsFinite(distance))
            throw new OverflowException("The distance to the body exceeds double precision.");
        if (distance <= radius)
            return false;

        // Work in units of center distance. Even the largest positions stay off the GPU.
        var direction = offset / distance;
        double r = radius / distance;
        double z = Vector3d.Dot(direction, Forward);
        if (z + r <= 0 || !float.IsNormal((float)r))
            return false;

        bool Bounds(double axis, double extent, out float min, out float max)
        {
            // Bound the sphere by its view-aligned box. If the box crosses the eye
            // plane, the side facing away from the optical axis can extend to infinity.
            double lower = axis - r, upper = axis + r;
            double left = lower >= 0 ? lower / (z + r) : z > r ? lower / (z - r) : double.NegativeInfinity;
            double right = upper <= 0 ? upper / (z + r) : z > r ? upper / (z - r) : double.PositiveInfinity;
            min = (float)Math.Max(-1, left / extent);
            max = (float)Math.Min(1, right / extent);
            return min < max;
        }

        if (!Bounds(Vector3d.Dot(direction, Right), HalfWidth, out float x0, out float x1) ||
            !Bounds(Vector3d.Dot(direction, Up), HalfHeight, out float y0, out float y1))
            return false;

        sphere = new(direction, distance, radius, new(x0, y0), new(x1, y1));
        return true;
    }
}
