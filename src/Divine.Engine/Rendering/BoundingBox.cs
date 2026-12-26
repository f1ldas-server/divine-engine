using System.Numerics;

namespace Divine.Engine.Rendering;

/// <summary>Axis-aligned bounds in the same coordinate system as the source vertices.</summary>
public readonly struct BoundingBox
{
    public Vector3 Min { get; }
    public Vector3 Max { get; }

    public BoundingBox(Vector3 min, Vector3 max)
    {
        static bool Finite(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);
        if (!Finite(min) || !Finite(max) || min.X > max.X || min.Y > max.Y || min.Z > max.Z)
            throw new ArgumentException("Supply finite bounds with min <= max on each axis.");
        Min = min;
        Max = max;
    }

    /// <summary>
    /// Conservatively test against all six OpenGL clip planes. Pass model * view * projection
    /// for System.Numerics row vectors. Touching a plane counts as visible.
    /// </summary>
    public bool IntersectsFrustum(in Matrix4x4 localToClip)
    {
        // For each axis a, the two inside half-spaces are w + a >= 0 and w - a >= 0.
        // Pulling these planes into local space also handles shear and mirrored models.
        var w = new Vector4(localToClip.M14, localToClip.M24, localToClip.M34, localToClip.M44);
        var extent = new Vector4(Vector3.Max(Vector3.Abs(Min), Vector3.Abs(Max)), 1);
        return IntersectsPair(w, new(localToClip.M11, localToClip.M21, localToClip.M31, localToClip.M41), extent)
            && IntersectsPair(w, new(localToClip.M12, localToClip.M22, localToClip.M32, localToClip.M42), extent)
            && IntersectsPair(w, new(localToClip.M13, localToClip.M23, localToClip.M33, localToClip.M43), extent);
    }

    private bool IntersectsPair(Vector4 w, Vector4 axis, Vector4 extent)
    {
        // Scale the roundoff margin before subtraction, especially at the far plane.
        float margin = 1e-6f * Vector4.Dot(Vector4.Abs(w) + Vector4.Abs(axis), extent);
        return !Outside(w + axis, margin) && !Outside(w - axis, margin);
    }

    private bool Outside(Vector4 plane, float margin)
    {
        // If even the furthest corner is outside, the entire box is outside.
        var corner = new Vector4(plane.X >= 0 ? Max.X : Min.X, plane.Y >= 0 ? Max.Y : Min.Y,
            plane.Z >= 0 ? Max.Z : Min.Z, 1);
        return Vector4.Dot(corner, plane) < -margin;
    }
}
