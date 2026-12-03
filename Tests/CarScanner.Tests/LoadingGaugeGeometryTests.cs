using CarScanner.Controls;

namespace CarScanner.Tests;

/// <summary>The opening-screen ring: a 270° arc from the lower left, over the top, to the lower right, with ticks outside it.</summary>
public sealed class LoadingGaugeGeometryTests
{
    private const double Tolerance = 0.05;

    [Fact]
    public void Arc_starts_at_the_lower_left()
    {
        var start = LoadingGaugeGeometry.PointAtProgress(0);
        Assert.InRange(start.X, 56.6 - Tolerance, 56.6 + Tolerance);
        Assert.InRange(start.Y, 223.4 - Tolerance, 223.4 + Tolerance);
    }

    [Fact]
    public void Half_way_is_the_top_of_the_ring()
    {
        var top = LoadingGaugeGeometry.PointAtProgress(0.5);
        Assert.InRange(top.X, 140 - Tolerance, 140 + Tolerance);
        Assert.InRange(top.Y, 22 - Tolerance, 22 + Tolerance);
    }

    [Fact]
    public void Arc_ends_at_the_lower_right()
    {
        var end = LoadingGaugeGeometry.PointAtProgress(1);
        Assert.InRange(end.X, 223.4 - Tolerance, 223.4 + Tolerance);
        Assert.InRange(end.Y, 223.4 - Tolerance, 223.4 + Tolerance);
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(2, 1)]
    public void Progress_outside_zero_to_one_is_clamped(double given, double used)
    {
        var a = LoadingGaugeGeometry.PointAtProgress(given);
        var b = LoadingGaugeGeometry.PointAtProgress(used);
        Assert.Equal(b.X, a.X, 6);
        Assert.Equal(b.Y, a.Y, 6);
    }

    [Fact]
    public void Empty_arc_is_one_point_and_a_full_arc_ends_exactly_at_the_end()
    {
        Assert.Single(LoadingGaugeGeometry.ArcPoints(0));

        var full = LoadingGaugeGeometry.ArcPoints(1);
        var end = LoadingGaugeGeometry.PointAtProgress(1);
        Assert.True(full.Count > 100);
        Assert.Equal(end.X, full[^1].X, 6);
        Assert.Equal(end.Y, full[^1].Y, 6);
    }

    [Fact]
    public void Ticks_cover_the_arc_with_a_long_one_every_third()
    {
        var first = LoadingGaugeGeometry.Tick(0);
        Assert.True(first.Major);
        Assert.InRange(first.X1, 50.9 - Tolerance, 50.9 + Tolerance);
        Assert.InRange(first.Y1, 229.1 - Tolerance, 229.1 + Tolerance);
        Assert.InRange(first.X2, 43.1 - Tolerance, 43.1 + Tolerance);
        Assert.InRange(first.Y2, 236.9 - Tolerance, 236.9 + Tolerance);

        Assert.False(LoadingGaugeGeometry.Tick(1).Major);
        Assert.False(LoadingGaugeGeometry.Tick(2).Major);
        Assert.True(LoadingGaugeGeometry.Tick(3).Major);

        var last = LoadingGaugeGeometry.Tick(LoadingGaugeGeometry.TickCount - 1);
        Assert.True(last.Major);
        Assert.InRange(last.X1, 229.1 - Tolerance, 229.1 + Tolerance);
    }

    [Fact]
    public void Everything_stays_inside_the_design_square()
    {
        for (var i = 0; i < LoadingGaugeGeometry.TickCount; i++)
        {
            var tick = LoadingGaugeGeometry.Tick(i);
            foreach (var value in new[] { tick.X1, tick.Y1, tick.X2, tick.Y2 })
                Assert.InRange(value, 0, LoadingGaugeGeometry.DesignSize);
        }
    }

    [Fact]
    public void The_opening_screen_uses_the_themed_ring_and_the_theme_resources()
    {
        var page = File.ReadAllText(FindRepoFile("Views/LoadingPage.xaml.cs"));
        foreach (var resource in new[] { "PageBg", "Primary", "BorderColor", "SubTextColor" })
            Assert.Contains("\"" + resource + "\"", page);
        Assert.Contains("loading_intro_shown_v1", page);

        var xaml = File.ReadAllText(FindRepoFile("Views/LoadingPage.xaml"));
        Assert.Contains("LoadingGaugeView", xaml);
    }

    private static string FindRepoFile(string relative)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, relative)))
            dir = dir.Parent;
        return dir is null ? throw new FileNotFoundException(relative) : Path.Combine(dir.FullName, relative);
    }
}
