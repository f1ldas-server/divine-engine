using System.Numerics;
using Divine.Engine.Rendering;

namespace Divine.Engine.Desktop.Rendering;

/// <summary>Non-owning, finest-first mesh variants sharing one local coordinate system.</summary>
public sealed class MeshLodGroup
{
    private readonly LodSelector _selector;
    private readonly Mesh[] _meshes;

    public BoundingBox Bounds { get; }
    public int Count => _meshes.Length;
    public Mesh this[int level] => _meshes[level];

    public MeshLodGroup(LodSelector selector, params Mesh[] meshes)
    {
        ArgumentNullException.ThrowIfNull(selector);
        ArgumentNullException.ThrowIfNull(meshes);
        if (meshes.Length != selector.LevelCount)
            throw new ArgumentException("Supply exactly one mesh per detail level.", nameof(meshes));

        // Variant silhouettes can differ. Always cull and measure against their union.
        Vector3 min = new(float.PositiveInfinity), max = new(float.NegativeInfinity);
        foreach (var mesh in meshes)
        {
            ArgumentNullException.ThrowIfNull(mesh);
            min = Vector3.Min(min, mesh.Bounds.Min);
            max = Vector3.Max(max, mesh.Bounds.Max);
        }
        Bounds = new BoundingBox(min, max);
        _selector = selector;
        _meshes = (Mesh[])meshes.Clone();
    }

    /// <summary>Return the mesh index, or -1 when the entire group falls outside the view.</summary>
    public int Select(in Matrix4x4 localToClip, int width, int height, int previousLevel = -1) =>
        _selector.Select(Bounds, localToClip, width, height, previousLevel);
}
