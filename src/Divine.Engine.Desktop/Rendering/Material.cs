using System.Numerics;

namespace Divine.Engine.Desktop.Rendering;

/// <summary>Reusable surface parameters for lit or unlit shaders. The caller retains ownership of the optional texture.</summary>
public sealed class Material
{
    /// <summary>RGBA multiplier in the range [0, 1]. Blending is controlled separately.</summary>
    public Vector4 BaseColor { get; }

    /// <summary>Optional color map, sampled on unit zero by compatible shaders.</summary>
    public Texture2D? BaseTexture { get; }

    public Material(Vector4 baseColor, Texture2D? baseTexture = null)
    {
        static bool Valid(float channel) => channel is >= 0 and <= 1;
        if (!Valid(baseColor.X) || !Valid(baseColor.Y) || !Valid(baseColor.Z) || !Valid(baseColor.W))
            throw new ArgumentOutOfRangeException(nameof(baseColor), "Each RGBA channel must be finite and in [0, 1].");

        BaseColor = baseColor;
        BaseTexture = baseTexture;
    }
}
