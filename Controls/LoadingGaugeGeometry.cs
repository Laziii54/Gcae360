namespace CarScanner.Controls;

/// <summary>
/// Geometry of the opening-screen gauge: a 270° arc that starts at the lower left and runs clockwise over the top to the lower right,
/// with tick marks outside it. Pure maths (no MAUI types) so it can be unit-tested; <see cref="LoadingGaugeView"/> draws it.
/// All numbers are in a 280 × 280 design square and are scaled by the view.
/// </summary>
public static class LoadingGaugeGeometry
{
    public const double DesignSize = 280;
    public const double Radius = 118;

    /// <summary>Start of the arc, in degrees clockwise from 3 o'clock on the screen (y points down), so 135° is the lower left.</summary>
    public const double StartDegrees = 135;

    public const double SweepDegrees = 270;

    /// <summary>One tick every 15° along the arc (both ends included); every third one is long.</summary>
    public const int TickCount = 19;

    /// <summary>The point on the arc after <paramref name="degrees"/> of sweep (0..270).</summary>
    public static (double X, double Y) PointAtSweep(double degrees, double radius = Radius)
    {
        var angle = (StartDegrees + Math.Clamp(degrees, 0, SweepDegrees)) * Math.PI / 180d;
        var centre = DesignSize / 2d;
        return (centre + radius * Math.Cos(angle), centre + radius * Math.Sin(angle));
    }

    /// <summary>The point at the end of the arc filled to <paramref name="progress"/> (0..1).</summary>
    public static (double X, double Y) PointAtProgress(double progress) =>
        PointAtSweep(SweepDegrees * Math.Clamp(progress, 0, 1));

    /// <summary>Points along the arc from the start to <paramref name="progress"/>, one every <paramref name="stepDegrees"/> and always ending exactly at the end.</summary>
    public static IReadOnlyList<(double X, double Y)> ArcPoints(double progress, double stepDegrees = 2)
    {
        var step = Math.Max(0.5, stepDegrees);
        var total = SweepDegrees * Math.Clamp(progress, 0, 1);
        var points = new List<(double X, double Y)>();
        for (var degrees = 0d; degrees < total; degrees += step)
            points.Add(PointAtSweep(degrees));
        points.Add(PointAtSweep(total));
        return points;
    }

    /// <summary>Inner and outer end of tick <paramref name="index"/> (0..<see cref="TickCount"/> - 1).</summary>
    public static (double X1, double Y1, double X2, double Y2, bool Major) Tick(int index)
    {
        var i = Math.Clamp(index, 0, TickCount - 1);
        var major = i % 3 == 0;
        var inner = PointAtSweep(15d * i, Radius + 8);
        var outer = PointAtSweep(15d * i, Radius + (major ? 19 : 14));
        return (inner.X, inner.Y, outer.X, outer.Y, major);
    }
}
