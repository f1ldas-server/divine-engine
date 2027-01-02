using Divine.Engine.Astronomy;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Divine.Engine.Tests;

[TestClass]
public sealed class KeplerOrbitTests
{
    private static readonly Vector3d X = new(1, 0, 0), Z = new(0, 0, 1);
    private static readonly KeplerOrbit Ellipse = new(10, 0.6, Math.Tau, X, Z);

    private static void Near(Vector3d expected, Vector3d actual, double tolerance = 1e-12) =>
        Assert.IsLessThan(tolerance, (expected - actual).Length(), $"Expected {expected}, got {actual}");

    [TestMethod]
    public void CircularOrbitRespectsPlaneAndSignedTime()
    {
        var orbit = new KeplerOrbit(20, 0, 8, 3 * Z, 2 * X);
        Near(new(0, -20, 0), orbit.Sample(2).Offset);
        Near(-5 * Math.PI * Z, orbit.Sample(2).Velocity);
        Near(new(0, 20, 0), orbit.Sample(-2).Offset);
        Assert.AreEqual(orbit.Sample(2), orbit.Sample(8e12 + 2));
    }

    [TestMethod]
    public void ApsidesHaveExpectedDistancesAndSpeeds()
    {
        Near(4 * X, Ellipse.Sample(0).Offset);
        Near(new(0, 20, 0), Ellipse.Sample(0).Velocity);
        Near(-16 * X, Ellipse.Sample(Math.PI).Offset);
        Near(new(0, -5, 0), Ellipse.Sample(Math.PI).Velocity);
    }

    [TestMethod]
    public void ReachesMinorAxisAtKeplerTime()
    {
        var state = Ellipse.Sample(Math.PI / 2 - 0.6);
        Near(new(-6, 8, 0), state.Offset);
        Near(-10 * X, state.Velocity);
    }

    [TestMethod]
    public void VelocityMatchesPositionDerivativeAndConservesAngularMomentum()
    {
        const double h = 1e-5;
        foreach (double t in new[] { -3.1, -0.5, 0.1, 2.4, 7.2 })
        {
            var state = Ellipse.Sample(t);
            Near(state.Velocity, (Ellipse.Sample(t + h).Offset - Ellipse.Sample(t - h).Offset) / (2 * h), 1e-7);
            Near(80 * Z, Vector3d.Cross(state.Offset, state.Velocity));
        }
    }

    [TestMethod]
    public void HighlyEccentricOrbitResolvesFastPeriapsisPassage()
    {
        const double e = 0.999999, angle = 0.001;
        var orbit = new KeplerOrbit(1, e, Math.Tau, X, Z);
        var state = orbit.Sample(angle - e * Math.Sin(angle));
        Near(new(Math.Cos(angle) - e, Math.Sqrt(1 - e * e) * Math.Sin(angle), 0), state.Offset);
        Assert.IsGreaterThan(1000d, state.Velocity.Length());
    }

    [TestMethod]
    public void RejectsUnboundOrDegenerateOrbitsAndInvalidTimes()
    {
        foreach (double value in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity, -1, 0 })
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new KeplerOrbit(value, 0, 1, X, Z));
            Assert.Throws<ArgumentOutOfRangeException>(() => new KeplerOrbit(1, 0, value, X, Z));
            if (value != 0)
                Assert.Throws<ArgumentOutOfRangeException>(() => new KeplerOrbit(1, value, 1, X, Z));
            if (!double.IsFinite(value))
                Assert.Throws<ArgumentOutOfRangeException>(() => Ellipse.Sample(value));
        }
        Assert.Throws<ArgumentOutOfRangeException>(() => new KeplerOrbit(1, 1, 1, X, Z));
        Assert.Throws<ArgumentException>(() => new KeplerOrbit(1, 0, 1, default, Z));
        Assert.Throws<ArgumentException>(() => new KeplerOrbit(1, 0, 1, X, default));
        Assert.Throws<ArgumentException>(() => new KeplerOrbit(1, 0, 1, X, -X));
    }
}
