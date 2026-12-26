using System.Numerics;

namespace Divine.Engine.Rendering;

/// <summary>Right-handed camera with a vertical field of view and OpenGL clip depth.</summary>
public sealed class PerspectiveCamera
{
    private readonly float _scale;
    private readonly float _depthScale;
    private readonly float _depthOffset;

    public float VerticalFieldOfViewDegrees { get; }
    public float NearPlane { get; }
    public float FarPlane { get; }
    public Vector3 Position { get; private set; }
    public Matrix4x4 View { get; private set; } = Matrix4x4.Identity;

    /// <summary>Start at the origin looking down negative Z with positive Y up.</summary>
    public PerspectiveCamera(float verticalFieldOfViewDegrees = 60f, float nearPlane = 0.1f, float farPlane = 1000f)
    {
        if (!(verticalFieldOfViewDegrees > 0 && verticalFieldOfViewDegrees < 180))
            throw new ArgumentOutOfRangeException(nameof(verticalFieldOfViewDegrees));
        if (!(nearPlane > 0) || !float.IsFinite(nearPlane))
            throw new ArgumentOutOfRangeException(nameof(nearPlane));
        if (!(farPlane > nearPlane) || !float.IsFinite(farPlane))
            throw new ArgumentOutOfRangeException(nameof(farPlane));

        VerticalFieldOfViewDegrees = verticalFieldOfViewDegrees;
        NearPlane = nearPlane;
        FarPlane = farPlane;
        _scale = (float)(1 / Math.Tan(verticalFieldOfViewDegrees * Math.PI / 360));
        if (!float.IsFinite(_scale))
            throw new ArgumentOutOfRangeException(nameof(verticalFieldOfViewDegrees));

        // Map camera-space -near and -far to -1 and +1 after the perspective divide.
        double range = (double)farPlane - nearPlane;
        _depthScale = (float)(-((double)farPlane + nearPlane) / range);
        _depthOffset = (float)(-2.0 * nearPlane * farPlane / range);
        if (!float.IsFinite(_depthOffset))
            throw new ArgumentOutOfRangeException(nameof(farPlane), "Depth range exceeds single precision.");
    }

    /// <summary>Set the view without changing the lens. Up must not be parallel to the viewing direction.</summary>
    public void LookAt(Vector3 position, Vector3 target, Vector3 up)
    {
        Vector3 backward = Vector3.Normalize(position - target);
        Vector3 right = Vector3.Cross(Vector3.Normalize(up), backward);
        if (!(right.LengthSquared() > 1e-12f))
            throw new ArgumentException("Supply distinct, finite camera points and a nonparallel up vector.");

        var view = Matrix4x4.CreateLookAt(position, target, Vector3.Normalize(up));
        if (!float.IsFinite(view.M41) || !float.IsFinite(view.M42) || !float.IsFinite(view.M43))
            throw new ArgumentException("The view exceeds single precision.");
        Position = position;
        View = view;
    }

    /// <summary>Use the drawable framebuffer width divided by its height.</summary>
    public Matrix4x4 GetProjection(float aspectRatio)
    {
        float horizontal = _scale / aspectRatio;
        if (!(horizontal > 0) || !float.IsFinite(horizontal))
            throw new ArgumentOutOfRangeException(nameof(aspectRatio));

        return new Matrix4x4(
            horizontal, 0, 0, 0,
            0, _scale, 0, 0,
            0, 0, _depthScale, -1,
            0, 0, _depthOffset, 0);
    }

    /// <summary>For System.Numerics row vectors, prepend the model matrix on the left.</summary>
    public Matrix4x4 GetViewProjection(float aspectRatio) => View * GetProjection(aspectRatio);
}
