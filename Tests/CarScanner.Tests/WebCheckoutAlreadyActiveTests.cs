using CarScanner.Api.Services;

namespace CarScanner.Tests;

/// <summary>
/// The web checkout must not start a bank payment for a plan the account already has (a new purchase would only
/// be added after the current end date), while plans that add something new and one-time packs stay purchasable.
/// </summary>
public sealed class WebCheckoutAlreadyActiveTests
{
    private static readonly DateTimeOffset ObdEnd = new(2026, 12, 20, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset VinEnd = new(2026, 12, 25, 0, 0, 0, TimeSpan.Zero);

    private static AccessInfo ObdOnly => new(true, false, "obd", ObdEnd, null);
    private static AccessInfo VinOnly => new(false, true, "vin", null, VinEnd);
    private static AccessInfo Full => new(true, true, "full", ObdEnd, VinEnd);

    [Fact]
    public void Account_without_access_can_buy_every_plan()
    {
        Assert.False(ProductCatalog.IsAlreadyCovered(ProductCatalog.ObdMonthly, AccessInfo.None));
        Assert.False(ProductCatalog.IsAlreadyCovered(ProductCatalog.VinMonthly, AccessInfo.None));
        Assert.False(ProductCatalog.IsAlreadyCovered(ProductCatalog.FullMonthly, AccessInfo.None));
    }

    [Fact]
    public void Active_obd_blocks_a_second_obd_purchase()
    {
        Assert.True(ProductCatalog.IsAlreadyCovered(ProductCatalog.ObdMonthly, ObdOnly));
        Assert.Equal(ObdEnd, ProductCatalog.CoveredUntil(ProductCatalog.ObdMonthly, ObdOnly));
    }

    [Fact]
    public void Active_vin_blocks_a_second_vin_purchase()
    {
        Assert.True(ProductCatalog.IsAlreadyCovered(ProductCatalog.VinMonthly, VinOnly));
        Assert.Equal(VinEnd, ProductCatalog.CoveredUntil(ProductCatalog.VinMonthly, VinOnly));
    }

    [Fact]
    public void Upgrade_to_a_plan_that_adds_something_is_still_allowed()
    {
        Assert.False(ProductCatalog.IsAlreadyCovered(ProductCatalog.FullMonthly, ObdOnly));
        Assert.False(ProductCatalog.IsAlreadyCovered(ProductCatalog.FullMonthly, VinOnly));
        Assert.False(ProductCatalog.IsAlreadyCovered(ProductCatalog.VinMonthly, ObdOnly));
        Assert.False(ProductCatalog.IsAlreadyCovered(ProductCatalog.ObdMonthly, VinOnly));
    }

    [Fact]
    public void Full_access_covers_every_plan_and_reports_the_earlier_end()
    {
        Assert.True(ProductCatalog.IsAlreadyCovered(ProductCatalog.ObdMonthly, Full));
        Assert.True(ProductCatalog.IsAlreadyCovered(ProductCatalog.VinMonthly, Full));
        Assert.True(ProductCatalog.IsAlreadyCovered(ProductCatalog.FullMonthly, Full));
        Assert.Equal(ObdEnd, ProductCatalog.CoveredUntil(ProductCatalog.FullMonthly, Full));
    }

    [Theory]
    [InlineData(ProductCatalog.VinPack5)]
    [InlineData(ProductCatalog.VinPack10)]
    [InlineData(ProductCatalog.VinSingle)]
    public void One_time_packs_are_never_blocked(string productId)
    {
        Assert.False(ProductCatalog.IsAlreadyCovered(productId, Full));
    }

    [Fact]
    public void Unknown_product_is_not_covered()
    {
        Assert.False(ProductCatalog.IsAlreadyCovered(null, Full));
        Assert.False(ProductCatalog.IsAlreadyCovered("something.else", Full));
    }

    [Fact]
    public void Checkout_route_refuses_before_creating_a_payment_and_the_page_shows_the_date()
    {
        var program = File.ReadAllText(FindRepoFile("Backend/CarScanner.Api/Program.cs"));
        var route = program.IndexOf("\"/api/web/checkout\"", StringComparison.Ordinal);
        var refusal = program.IndexOf("ALREADY_ACTIVE", route, StringComparison.Ordinal);
        var create = program.IndexOf("payments.CreateCheckoutAsync(", route, StringComparison.Ordinal);
        Assert.True(route >= 0 && refusal > route && refusal < create);

        var page = File.ReadAllText(FindRepoFile("Backend/CarScanner.Api/Services/WebPages.cs"));
        Assert.Contains("j.code==='ALREADY_ACTIVE'", page);
    }

    private static string FindRepoFile(string relative)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, relative)))
            dir = dir.Parent;
        return dir is null ? throw new FileNotFoundException(relative) : Path.Combine(dir.FullName, relative);
    }
}
