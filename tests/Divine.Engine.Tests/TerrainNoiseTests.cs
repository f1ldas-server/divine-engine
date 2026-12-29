using Divine.Engine.Terrain;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Divine.Engine.Tests;

[TestClass]
public sealed class TerrainNoiseTests
{
    [TestMethod]
    public void ReferenceValuesPinTheSeedAndInterpolation()
    {
        Assert.AreEqual(-0.4364774045548301, new TerrainNoise(0).Sample2D(0, 0), 1e-14);
        Assert.AreEqual(0.7083882670204924, new TerrainNoise(-17).Sample2D(-3.25, 8.5), 1e-14);
        var noise = new TerrainNoise(42, frequency: 0.25, octaves: 5);
        Assert.AreEqual(0.3660998923341206, noise.Sample2D(1.125, -2.5), 1e-14);
        Assert.AreEqual(0.2151103238619352, noise.Sample3D(1.125, -2.5, 4.75), 1e-14);
        var custom = new TerrainNoise(2401, 0.05, 6, 2.1, 0.64);
        Assert.AreEqual(0.07278637061320194, custom.Sample3D(-89.4, 22.17, 0.155), 1e-13);
    }

    [TestMethod]
    public void SamplesAreIndependentOfTraversalOrderAndThread()
    {
        var shared = new TerrainNoise(int.MinValue, 0.015625, 7);
        var other = new TerrainNoise(int.MinValue, 0.015625, 7);
        var expected = new double[1024];
        for (int i = expected.Length - 1; i >= 0; i--)
            expected[i] = other.Sample3D(i - 700, 0.7, i / 3.0);

        var actual = new double[expected.Length];
        Parallel.For(0, actual.Length, i => actual[i] = shared.Sample3D(i - 700, 0.7, i / 3.0));
        CollectionAssert.AreEqual(expected, actual);
    }

    [TestMethod]
    public void BothSignsOfCoordinatesAndSeedsProduceBoundedVariation()
    {
        var a = new TerrainNoise(int.MaxValue, octaves: 16, persistence: 1);
        var b = new TerrainNoise(-1, octaves: 16, persistence: 1);
        double lowest = 1, highest = -1;
        for (int x = -24; x <= 24; x++)
        for (int y = -24; y <= 24; y++)
        {
            double value = a.Sample3D(x / 8.0, y / 8.0, 0.3);
            Assert.IsTrue(value is >= -1 and <= 1);
            lowest = Math.Min(lowest, value);
            highest = Math.Max(highest, value);
        }
        Assert.IsTrue(lowest < -0.1 && highest > 0.1);
        Assert.AreNotEqual(a.Sample2D(0, 0), b.Sample2D(0, 0));
        Assert.AreNotEqual(a.Sample2D(1, -3), a.Sample2D(1 + 256, -3));
    }

    [TestMethod]
    public void FrequencyScalesAllAxesAndZeroSliceMatches2D()
    {
        var scaled = new TerrainNoise(7, 0.125, 4);
        var unit = new TerrainNoise(7, 1, 4);
        Assert.AreEqual(unit.Sample3D(-2, 0.25, 0.5), scaled.Sample3D(-16, 2, 4));
        Assert.AreEqual(scaled.Sample2D(-16, 2), scaled.Sample3D(-16, 2, 0));
        Assert.AreNotEqual(scaled.Sample2D(-16, 2), scaled.Sample3D(-16, 2, 4));
    }

    [TestMethod]
    public void AdjacentCellsMeetSmoothlyAtPositiveAndNegativeBoundaries()
    {
        var noise = new TerrainNoise(19);
        const double delta = 0.0001;
        foreach (double boundary in new[] { -3.0, 0, 4 })
        foreach (double side in new[] { -delta, delta })
        {
            double x = boundary + side;
            Assert.AreEqual(noise.Sample2D(boundary, 0.7), noise.Sample2D(x, 0.7), 3e-11);
            Assert.AreEqual(noise.Sample2D(0.4, boundary), noise.Sample2D(0.4, x), 3e-11);
            Assert.AreEqual(noise.Sample3D(0.4, -0.3, boundary), noise.Sample3D(0.4, -0.3, x), 3e-11);
        }
    }

    [TestMethod]
    public void TwoOctavesNormalizeByTheirCombinedWeight()
    {
        double first = new TerrainNoise(15).Sample2D(1.7, -0.6);
        double equal = new TerrainNoise(15, octaves: 2, persistence: 1).Sample2D(1.7, -0.6);
        double second = 2 * equal - first;
        double weighted = new TerrainNoise(15, octaves: 2, persistence: 0.25).Sample2D(1.7, -0.6);
        Assert.AreNotEqual(first, second);
        Assert.AreEqual((first + 0.25 * second) / 1.25, weighted, 1e-14);
    }

    [TestMethod]
    public void InvalidSettingsAndOverflowingFrequenciesAreRejected()
    {
        foreach (double invalid in new[] { 0, -1, double.NaN, double.PositiveInfinity })
        {
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new TerrainNoise(0, frequency: invalid));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new TerrainNoise(0, lacunarity: invalid));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new TerrainNoise(0, persistence: invalid));
        }
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new TerrainNoise(0, octaves: 0));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new TerrainNoise(0, octaves: 17));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new TerrainNoise(0, persistence: 1.1));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new TerrainNoise(0, lacunarity: 0.9));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new TerrainNoise(0, double.MaxValue, 2));
    }

    [TestMethod]
    public void CoordinateLimitsApplyAfterScalingTheFinestOctave()
    {
        var noise = new TerrainNoise(5, 2, 3);
        double limit = 1L << 49;
        foreach (double invalid in new[] { double.NaN, double.NegativeInfinity, limit, -limit, double.MaxValue })
        {
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => noise.Sample2D(invalid, 0));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => noise.Sample2D(0, invalid));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => noise.Sample3D(0, 0, invalid));
        }
        Assert.IsTrue(double.IsFinite(noise.Sample2D(-limit + 0.5, limit - 0.5)));
        Assert.AreNotEqual(noise.Sample2D(1L << 35, 1), noise.Sample2D((1L << 35) + 0.125, 1));
    }
}
