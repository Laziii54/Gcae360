using CarScanner.Api.Services;

namespace CarScanner.Tests;

/// <summary>
/// Owner decision (1.1.4): the plans cost the same wherever they are bought. OBD PRO and VIN PRO are priced
/// alike, and the website's dollar prices are the iPhone app's App Store prices ($1.99 / $1.99 / $2.99).
/// The lari prices keep the same shape (4.99 / 4.99 / 7.99).
/// </summary>
public sealed class PlanPriceTests
{
    [Theory]
    [InlineData("GEL")]
    [InlineData("USD")]
    public void ObdAndVinCostTheSame_AndFullCostsMore(string currency)
    {
        var obd = WebPaymentService.PriceFor(ProductCatalog.ObdMonthly, currency);
        var vin = WebPaymentService.PriceFor(ProductCatalog.VinMonthly, currency);
        var full = WebPaymentService.PriceFor(ProductCatalog.FullMonthly, currency);

        Assert.NotNull(obd);
        Assert.Equal(obd, vin);
        Assert.True(full > obd);

        // The yearly plans (no longer sold) follow the same rule.
        Assert.Equal(
            WebPaymentService.PriceFor(ProductCatalog.ObdYearly, currency),
            WebPaymentService.PriceFor(ProductCatalog.VinYearly, currency));
    }

    [Fact]
    public void TheWebsiteDollarPrices_AreTheAppStorePrices()
    {
        Assert.Equal(1.99m, WebPaymentService.UsdPriceFor(ProductCatalog.ObdMonthly));
        Assert.Equal(1.99m, WebPaymentService.UsdPriceFor(ProductCatalog.VinMonthly));
        Assert.Equal(2.99m, WebPaymentService.UsdPriceFor(ProductCatalog.FullMonthly));
    }

    [Fact]
    public void TheLariPrices_AreUnchangedForObdAndFull_AndVinNowMatchesObd()
    {
        Assert.Equal(4.99m, WebPaymentService.PriceFor(ProductCatalog.ObdMonthly));
        Assert.Equal(4.99m, WebPaymentService.PriceFor(ProductCatalog.VinMonthly));
        Assert.Equal(7.99m, WebPaymentService.PriceFor(ProductCatalog.FullMonthly));
    }

    [Fact]
    public void TheCrossedOutReferencePrices_StayConsistentWithThePlans()
    {
        // OBD and VIN show the same "was" price, and Full's is the two plans bought separately.
        Assert.Equal(
            WebPaymentService.AnchorPriceFor(ProductCatalog.ObdMonthly),
            WebPaymentService.AnchorPriceFor(ProductCatalog.VinMonthly));

        Assert.Equal(
            WebPaymentService.PriceFor(ProductCatalog.ObdMonthly)!.Value + WebPaymentService.PriceFor(ProductCatalog.VinMonthly)!.Value,
            WebPaymentService.AnchorPriceFor(ProductCatalog.FullMonthly));

        // Every plan is shown cheaper than its reference price.
        foreach (var id in new[] { ProductCatalog.ObdMonthly, ProductCatalog.VinMonthly, ProductCatalog.FullMonthly })
            Assert.True(WebPaymentService.PriceFor(id) < WebPaymentService.AnchorPriceFor(id), id);
    }

    [Fact]
    public void TheDollarVinPacks_AreTheAppStorePrices()
    {
        // Confirmed by the owner (2026-11-26): the iPhone app sells 1 VIN for $1.49, +5 for $3.49, +10 for $5.99.
        Assert.Equal(1.49m, WebPaymentService.UsdPriceFor(ProductCatalog.VinSingle));
        Assert.Equal(3.49m, WebPaymentService.UsdPriceFor(ProductCatalog.VinPack5));
        Assert.Equal(5.99m, WebPaymentService.UsdPriceFor(ProductCatalog.VinPack10));
    }
}
