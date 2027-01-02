using System.Numerics;
using System.Text.Json.Serialization;

namespace Divine.Engine.Astronomy;

/// <summary>A finite double-precision displacement or direction. Equality compares components exactly.</summary>
public readonly record struct Vector3d
{
    public double X { get; }
    public double Y { get; }
    public double Z { get; }

    [JsonConstructor]
    public Vector3d(double x, double y, double z)
    {
        if (!double.IsFinite(x)) throw new ArgumentOutOfRangeException(nameof(x));
        if (!double.IsFinite(y)) throw new ArgumentOutOfRangeException(nameof(y));
        if (!double.IsFinite(z)) throw new ArgumentOutOfRangeException(nameof(z));
        X = x;
        Y = y;
        Z = z;
    }

    public Vector3d(Vector3 value) : this(value.X, value.Y, value.Z) { }

    public static Vector3d operator +(Vector3d a, Vector3d b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
    public static Vector3d operator -(Vector3d a, Vector3d b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
    public static Vector3d operator -(Vector3d v) => new(-v.X, -v.Y, -v.Z);
    public static Vector3d operator *(Vector3d v, double scale) => new(v.X * scale, v.Y * scale, v.Z * scale);
    public static Vector3d operator *(double scale, Vector3d v) => v * scale;

    public static Vector3d operator /(Vector3d v, double scale)
    {
        if (scale == 0 || !double.IsFinite(scale))
            throw new ArgumentOutOfRangeException(nameof(scale));
        return new(v.X / scale, v.Y / scale, v.Z / scale);
    }

    public static double Dot(Vector3d a, Vector3d b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;

    public static Vector3d Cross(Vector3d a, Vector3d b) =>
        new(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);

    /// <summary>Avoid overflow and underflow from squaring individual components.</summary>
    public double Length() => double.Hypot(double.Hypot(X, Y), Z);

    public Vector3d Normalized()
    {
        // Scale first so even vectors whose length exceeds double.MaxValue have a direction.
        double scale = Math.Max(Math.Abs(X), Math.Max(Math.Abs(Y), Math.Abs(Z)));
        if (scale == 0)
            throw new InvalidOperationException("The zero vector has no direction.");
        var scaled = this / scale;
        return scaled / scaled.Length();
    }

    /// <summary>Round a local vector to single precision. Reject overflow instead of returning infinity.</summary>
    public Vector3 ToVector3()
    {
        var result = new Vector3((float)X, (float)Y, (float)Z);
        if (!float.IsFinite(result.X) || !float.IsFinite(result.Y) || !float.IsFinite(result.Z))
            throw new OverflowException("The local vector exceeds single precision.");
        return result;
    }
}
