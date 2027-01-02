namespace Divine.Engine.Astronomy;

/// <summary>Displacement and velocity relative to the attracting focus.</summary>
public readonly record struct OrbitState(Vector3d Offset, Vector3d Velocity);

/// <summary>A fixed two-body ellipse. Time zero is periapsis.</summary>
public sealed class KeplerOrbit
{
    private readonly Vector3d _radial, _tangent;
    private readonly double _minorRatio;

    public double SemiMajorAxis { get; }
    public double Eccentricity { get; }
    public double Period { get; }

    /// <summary>
    /// Use consistent distance and time units. The normal follows the right-hand rule.
    /// Its component along the periapsis direction is ignored.
    /// </summary>
    public KeplerOrbit(double semiMajorAxis, double eccentricity, double period,
        Vector3d periapsisDirection, Vector3d normal)
    {
        if (!double.IsFinite(semiMajorAxis) || semiMajorAxis <= 0)
            throw new ArgumentOutOfRangeException(nameof(semiMajorAxis));
        if (!(eccentricity >= 0 && eccentricity < 1))
            throw new ArgumentOutOfRangeException(nameof(eccentricity));
        if (!double.IsFinite(period) || period <= 0)
            throw new ArgumentOutOfRangeException(nameof(period));
        if (periapsisDirection == default)
            throw new ArgumentException("Supply a periapsis direction.", nameof(periapsisDirection));
        _radial = periapsisDirection.Normalized();
        if (normal == default)
            throw new ArgumentException("Supply an orbital normal.", nameof(normal));
        var tangent = Vector3d.Cross(normal.Normalized(), _radial);
        if (tangent.Length() < 1e-12)
            throw new ArgumentException("The orbital plane is undefined.", nameof(normal));
        _tangent = tangent.Normalized();
        SemiMajorAxis = semiMajorAxis;
        Eccentricity = eccentricity;
        Period = period;
        _minorRatio = Math.Sqrt((1 - eccentricity) * (1 + eccentricity));
    }

    /// <summary>Sample at signed elapsed time since periapsis, without accumulating steps.</summary>
    public OrbitState Sample(double elapsed)
    {
        if (!double.IsFinite(elapsed))
            throw new ArgumentOutOfRangeException(nameof(elapsed));

        double mean = Math.IEEERemainder(elapsed, Period) / Period * Math.Tau;
        double anomaly = EccentricAnomaly(mean);
        var (sin, cos) = Math.SinCos(anomaly);
        double loss = 2 * Math.Pow(Math.Sin(anomaly / 2), 2);
        double speedScale = SemiMajorAxis / Period * Math.Tau /
            ((1 - Eccentricity) + Eccentricity * loss);
        return new(
            SemiMajorAxis * (((1 - Eccentricity) - loss) * _radial + (_minorRatio * sin) * _tangent),
            speedScale * (-sin * _radial + (_minorRatio * cos) * _tangent));
    }

    private double EccentricAnomaly(double mean)
    {
        if (Eccentricity == 0 || mean == 0) return mean;

        // E - e sin(E) is monotone. Bracket the positive root even for near-parabolic ellipses.
        double target = Math.Abs(mean);
        double low = target, high = Math.Min(Math.PI, target / (1 - Eccentricity));
        for (int i = 0; i < 80; i++)
        {
            double mid = (low + high) / 2;
            if (mid == low || mid == high) break;
            // Avoid cancellation in E - sin(E) close to periapsis.
            double square = mid * mid;
            double difference = mid < 0.01
                ? mid * square * (1.0 / 6 - square * (1.0 / 120 - square / 5040))
                : mid - Math.Sin(mid);
            double m = (1 - Eccentricity) * mid + Eccentricity * difference;
            if (m < target) low = mid;
            else high = mid;
        }
        return Math.CopySign((low + high) / 2, mean);
    }
}
