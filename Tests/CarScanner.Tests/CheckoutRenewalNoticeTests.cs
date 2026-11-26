namespace CarScanner.Tests;

/// <summary>
/// There is one automatic payment per account: starting a new one cancels the older one (the days already
/// paid for stay). The website says so before the payment, in both languages, and points to Full PRO.
/// </summary>
public sealed class CheckoutRenewalNoticeTests
{
    private static string Page()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "CarScanner.csproj")))
            dir = dir.Parent;
        var root = dir?.FullName ?? throw new InvalidOperationException("repository root not found");
        return File.ReadAllText(Path.Combine(root, "Backend", "CarScanner.Api", "Services", "WebPages.cs")).Replace("\r\n", "\n");
    }

    [Fact]
    public void TheAutoRenewOption_SaysThatANewOneReplacesTheOlderOne()
    {
        var page = Page();

        Assert.Contains("id=\"autoReplace\"", page);
        Assert.Contains("replaces any other automatic payment on this account", page);   // English
        Assert.Contains("ჩაანაცვლებს ამ ანგარიშის სხვა ავტომატურ განახლებას", page);        // Georgian
    }

    [Fact]
    public void FullPro_GetsItsOwnWording_BecauseItReplacesBothSinglePlans()
    {
        var page = Page();

        Assert.Contains("planOf(p)", page);
        Assert.Contains("pl==='full'", page);
        Assert.Contains("Full PRO replaces any OBD PRO or VIN PRO automatic payment", page);
    }

    [Fact]
    public void TheNotice_IsBackedByWhatTheServerReallyDoes()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "CarScanner.csproj")))
            dir = dir.Parent;
        var source = File.ReadAllText(Path.Combine(
            dir!.FullName, "Backend", "CarScanner.Api", "Services", "WebSubscriptions.cs")).Replace("\r\n", "\n");

        // If this rule ever changes (for example to allow two automatic payments), the notice must change too.
        var start = source.IndexOf("public async Task StartSubscriptionAsync", StringComparison.Ordinal);
        Assert.True(start >= 0);
        var body = source[start..Math.Min(source.Length, start + 1800)];
        Assert.Contains("foreach (var old in await ListOpenSubscriptionsAsync(order.UserId, ct))", body);
        Assert.Contains("CancelCoreAsync(old, ct)", body);
    }

    private static string Source(params string[] path)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "CarScanner.csproj")))
            dir = dir.Parent;
        return File.ReadAllText(Path.Combine(new[] { dir!.FullName }.Concat(path).ToArray())).Replace("\r\n", "\n");
    }

    [Fact]
    public void ASubscriberPayingMoreThanToday_IsToldAboutTheLowerPrice()
    {
        var status = Source("Backend", "CarScanner.Api", "Services", "WebSubscriptions.cs");
        var program = Source("Backend", "CarScanner.Api", "Program.cs");
        var page = Source("Backend", "CarScanner.Api", "Services", "WebPages.cs");

        // The bank charges the amount of the order the card was saved on and it cannot be changed, so the
        // person is offered to subscribe again; only an active/past-due plan that is cheaper today is flagged.
        Assert.Contains("decimal? CheaperPrice = null", status);
        Assert.Contains("WebPaymentService.PriceFor(sub.ProductId, sub.Currency) is { } today && today < sub.Amount", status);
        Assert.Contains("cheaperPrice = status.CheaperPrice", program);
        Assert.Contains("s.cheaperPrice!=null", page);
    }
}
