namespace CarScanner.Tests;

/// <summary>
/// Dollar payments (website visitors outside Georgia) must never be shown as lari or added to the lari revenue:
/// the admin page used to print every amount with a lari sign and to sum both currencies into one number.
/// </summary>
public sealed class AdminCurrencyTests
{
    private static string Source(params string[] path)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "CarScanner.csproj")))
            dir = dir.Parent;
        return File.ReadAllText(Path.Combine(new[] { dir!.FullName }.Concat(path).ToArray())).Replace("\r\n", "\n");
    }

    [Fact]
    public void TheRevenue_KeepsLariAndDollarsApart()
    {
        var service = Source("Backend", "CarScanner.Api", "Services", "AdminService.cs");

        Assert.Contains("SELECT Amount, CreatedAt, ProductId, Currency FROM WebOrders WHERE Status='paid'", service);
        Assert.Contains("if (usd) usdTotal += amount; else revTotal += amount;", service);
        Assert.Contains("if (usd) usdMonth += amount; else revMonth += amount;", service);
    }

    [Fact]
    public void EveryOrderAmount_IsShownInItsOwnCurrency()
    {
        var pages = Source("Backend", "CarScanner.Api", "Services", "AdminPages.cs");
        var program = Source("Backend", "CarScanner.Api", "Program.cs");

        Assert.Contains("WebPaymentService.FormatPrice(o.Amount, o.Currency)", pages);
        Assert.DoesNotContain("o.Amount.ToString(\"0.00\", CultureInfo.InvariantCulture) + \" ₾", pages);
        Assert.DoesNotContain("{order.Amount} ₾", program);
    }
}
