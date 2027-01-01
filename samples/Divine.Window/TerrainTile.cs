using System.Numerics;
using Divine.Engine.Desktop;
using Divine.Engine.Desktop.Rendering;
using Divine.Engine.Rendering;
using Divine.Engine.Terrain;

// One independently selectable patch in either the planar or spherical viewer.
internal sealed class TerrainTile : IDisposable
{
    public MeshLodGroup Group { get; }
    public CubeFace? Face { get; }
    public Matrix4x4 Model = Matrix4x4.Identity;
    public int Previous = -1;
    public int VisibleLevel { get; private set; } = -1;

    public TerrainTile(WindowApplication window, TerrainMesh surface, LodSelector selector)
    {
        Face = surface.Face;
        var variants = new Mesh[selector.LevelCount];
        try
        {
            for (int level = 0; level < variants.Length; level++)
                variants[level] = window.CreateTerrainMesh(surface.CreateLod(1 << level));
            Group = new MeshLodGroup(selector, variants);
        }
        catch
        {
            foreach (var variant in variants)
                variant?.Dispose();
            throw;
        }
    }

    public bool Select(Matrix4x4 vp, int width, int height, bool full, ref ShadowCaster caster)
    {
        Previous = Group.Select(Model * vp, width, height, Previous);
        VisibleLevel = full && Previous >= 0 ? 0 : Previous;
        // Off-screen terrain still casts shadows. Keep it at full detail.
        var mesh = Group[Math.Max(0, VisibleLevel)];
        if (caster.Mesh == mesh && caster.Model == Model)
            return false;
        caster = new ShadowCaster(mesh, Model);
        return true;
    }

    public void Dispose()
    {
        for (int i = 0; i < Group.Count; i++)
            Group[i].Dispose();
    }
}
