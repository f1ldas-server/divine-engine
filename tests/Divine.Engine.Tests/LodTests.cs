using System.Numerics;
using Divine.Engine.Desktop;
using Divine.Engine.Desktop.Rendering;
using Divine.Engine.Rendering;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Divine.Engine.Tests;

[TestClass]
public sealed class LodTests
{
    private static readonly BoundingBox Unit = new(-Vector3.One, Vector3.One);
    private static readonly LodSelector Selector = new([200, 50]);

    [TestMethod]
    public void InvalidThresholdsDimensionsAndHistoryAreRejected()
    {
        foreach (float invalid in new[] { -1, 0, float.NaN, float.PositiveInfinity, 200, 300 })
            Assert.ThrowsExactly<ArgumentException>(() => new LodSelector([200, invalid]));
        foreach (float margin in new[] { -0.1f, 1f, float.NaN })
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new LodSelector([100], margin));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Selector.Select(Unit, Matrix4x4.Identity, 0, 100));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Selector.Select(Unit, Matrix4x4.Identity, 100, -1));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Selector.Select(Unit, Matrix4x4.Identity, 100, 100, 3));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Selector.Select(Unit, Matrix4x4.Identity, 100, 100, -2));
        Assert.ThrowsExactly<ArgumentException>(() => new MeshLodGroup(Selector));
    }

    [TestMethod]
    public void ThresholdsAreCopiedAndSizeUsesBothFramebufferAxes()
    {
        float[] thresholds = [200, 50];
        var selector = new LodSelector(thresholds);
        thresholds[0] = 900;
        Assert.AreEqual(3, selector.LevelCount);
        var model = Matrix4x4.CreateScale(-0.5f, 0.25f, 0.1f);
        Assert.AreEqual(0, selector.Select(Unit, model, 400, 200));
        Assert.AreEqual(1, selector.Select(Unit, model, 100, 200));
        Assert.AreEqual(2, selector.Select(Unit, model, 80, 100));
        Assert.AreEqual(0, selector.Select(Unit, model, 100, 800));
        Assert.AreEqual(0, new LodSelector([]).Select(Unit, model, 80, 100));
    }

    [TestMethod]
    public void HistoryIsPerObjectAndLargeJumpsSkipIntermediateLevels()
    {
        int Select(int pixels, int level) => Selector.Select(Unit, Matrix4x4.CreateScale(0.5f), pixels * 2, 20, level);
        Assert.AreEqual(0, Select(185, 0));
        Assert.AreEqual(1, Select(215, 1));
        Assert.AreEqual(1, Select(179, 0));
        Assert.AreEqual(0, Select(221, 1));
        Assert.AreEqual(2, Select(54, 2));
        Assert.AreEqual(2, Select(12, 0));
        Assert.AreEqual(0, Select(450, 2));
        Assert.AreEqual(1, Select(185, -1));
    }

    [TestMethod]
    public void PerspectiveRespondsToDistanceLensAndNearPlane()
    {
        var camera = new PerspectiveCamera(90, 1, 200);
        var projection = camera.GetProjection(1);
        int At(float distance) => Selector.Select(Unit, Matrix4x4.CreateTranslation(0, 0, -distance) * projection, 800, 800);
        Assert.AreEqual(0, At(4));
        Assert.AreEqual(1, At(10));
        Assert.AreEqual(2, At(40));
        Assert.AreEqual(-1, At(-4));
        Assert.AreEqual(-1, At(210));
        Assert.AreEqual(0, At(0.5f));
        var narrower = new PerspectiveCamera(30, 1, 200);
        Assert.AreEqual(0, Selector.Select(Unit, Matrix4x4.CreateTranslation(0, 0, -10) * narrower.GetProjection(1), 800, 800));
    }

    [TestMethod]
    public void PartiallyClippedBoundsKeepTheirFullProjectedSize()
    {
        var edge = Matrix4x4.CreateScale(0.5f) * Matrix4x4.CreateTranslation(1.45f, 0, 0);
        Assert.AreEqual(0, Selector.Select(Unit, edge, 600, 100));
        edge.M41 = 1.6f;
        Assert.AreEqual(-1, Selector.Select(Unit, edge, 600, 100));
    }

    [TestMethod, TestCategory("GPU"), DoNotParallelize]
    public void MeshGroupUsesUnionBoundsAndPreservesVariantOrder()
    {
        var window = new WindowApplication("LOD check", 320, 240);
        bool checkedGroup = false;
        window.Rendering += (width, height) =>
        {
            Mesh Make(float x) => window.CreateMesh([
                new(new Vector3(x, 0, 0), Vector3.One), new(new Vector3(x + 0.2f, 0, 0), Vector3.One),
                new(new Vector3(x, 0.2f, 0), Vector3.One)
            ], [0, 1, 2]);
            using var fine = Make(2);
            using var coarse = Make(0);
            Mesh[] variants = [fine, coarse];
            var group = new MeshLodGroup(new LodSelector([100]), variants);
            variants[0] = coarse;
            Assert.IsFalse(fine.Bounds.IntersectsFrustum(Matrix4x4.Identity));
            Assert.AreEqual(0, group.Select(Matrix4x4.Identity, width, height));
            Assert.AreSame(fine, group[0]);
            Assert.AreSame(coarse, group[1]);
            Assert.AreEqual(1, group.Select(Matrix4x4.CreateScale(0.1f), width, height));
            checkedGroup = true;
            window.RequestStop();
        };
        GraphicsTestHost.Run(window);
        Assert.IsTrue(checkedGroup);
    }
}
