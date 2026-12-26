using System.Numerics;

namespace Divine.Engine.Rendering;

/// <summary>Choose a level by projected bounds in framebuffer pixels. Zero is finest, -1 is culled.</summary>
public sealed class LodSelector
{
    private readonly float[] _thresholds;
    private readonly float _hysteresis;

    public int LevelCount => _thresholds.Length + 1;

    /// <summary>Supply one descending pixel threshold per transition and a fractional switching margin.</summary>
    public LodSelector(ReadOnlySpan<float> thresholds, float hysteresis = 0.1f)
    {
        if (!(hysteresis >= 0 && hysteresis < 1))
            throw new ArgumentOutOfRangeException(nameof(hysteresis));
        float previous = float.PositiveInfinity;
        foreach (float pixels in thresholds)
        {
            if (!(pixels > 0 && pixels < previous))
                throw new ArgumentException("Thresholds must be finite, positive and strictly descending.", nameof(thresholds));
            previous = pixels;
        }
        _thresholds = thresholds.ToArray();
        _hysteresis = hysteresis;
    }

    /// <summary>
    /// Pass model * view * projection and this object's previous result for the same view.
    /// Use -1 for a fresh selection. Bounds must cover all representations.
    /// </summary>
    public int Select(in BoundingBox bounds, in Matrix4x4 localToClip, int width, int height, int previousLevel = -1)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        if (previousLevel < -1 || previousLevel >= LevelCount)
            throw new ArgumentOutOfRangeException(nameof(previousLevel));
        if (!bounds.IntersectsFrustum(localToClip))
            return -1;

        var min = new Vector2(float.PositiveInfinity);
        var max = new Vector2(float.NegativeInfinity);
        for (int i = 0; i < 8; i++)
        {
            var corner = new Vector3((i & 1) == 0 ? bounds.Min.X : bounds.Max.X,
                (i & 2) == 0 ? bounds.Min.Y : bounds.Max.Y, (i & 4) == 0 ? bounds.Min.Z : bounds.Max.Z);
            var clip = Vector4.Transform(new Vector4(corner, 1), localToClip);
            // A near-plane crossing can make a perspective divide unstable. Keep full detail.
            if (clip.W <= 0 || clip.Z <= -clip.W)
                return 0;
            var projected = new Vector2(clip.X, clip.Y) / clip.W;
            min = Vector2.Min(min, projected);
            max = Vector2.Max(max, projected);
        }

        // Measure the whole object, including portions beyond the viewport edges.
        float pixels = 0.5f * MathF.Max((max.X - min.X) * width, (max.Y - min.Y) * height);
        if (previousLevel == -1)
        {
            int initial = 0;
            while (initial < _thresholds.Length && pixels < _thresholds[initial])
                initial++;
            return initial;
        }

        // Walk multiple levels in one frame when the camera jumps.
        int level = previousLevel;
        while (level > 0 && pixels >= _thresholds[level - 1] * (1 + _hysteresis))
            level--;
        while (level < _thresholds.Length && pixels < _thresholds[level] * (1 - _hysteresis))
            level++;
        return level;
    }
}
