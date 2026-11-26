namespace CarScanner.Tests;

/// <summary>
/// The Android app shows the website's prices, so the price on the app and the price on the website must be in
/// the same currency. One rule (StoreLinks.WebsiteCurrency) decides it, the app passes it to the website in the
/// payment link, and the website honours it before applying its own guess from the browser.
/// </summary>
public sealed class CurrencyAgreementTests
{
    private static string Source(params string[] path)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "CarScanner.csproj")))
            dir = dir.Parent;
        return File.ReadAllText(Path.Combine(new[] { dir!.FullName }.Concat(path).ToArray())).Replace("\r\n", "\n");
    }

    [Fact]
    public void TheAppHasOneCurrencyRule_AndTheLinkCarriesItToTheWebsite()
    {
        var links = Source("Services", "StoreLinks.cs");
        var purchase = Source("Services", "PurchaseService.cs");

        Assert.Contains("public static string WebsiteCurrency()", links);
        Assert.Contains("LanguageCatalog.Current.Code == \"ka\"", links);          // Georgian app = lari
        Assert.Contains("query.Add(\"cur=\" + (WebsiteCurrency() == \"USD\" ? \"usd\" : \"gel\"));", links);

        // The prices on the PRO page use that same rule (no second copy of it).
        Assert.Contains("private static string WebsiteCurrency() => StoreLinks.WebsiteCurrency();", purchase);
    }

    [Fact]
    public void TheWebsite_HonoursTheCurrencyTheAppPassed_BeforeItsOwnGuess()
    {
        var page = Source("Backend", "CarScanner.Api", "Services", "WebPages.cs");

        var fromApp = page.IndexOf("cur=(gel|usd)", StringComparison.Ordinal);
        var ownGuess = page.IndexOf("var ge=tz==='Asia/Tbilisi'", StringComparison.Ordinal);
        var hashOverride = page.IndexOf("location.hash==='#usd'", StringComparison.Ordinal);

        Assert.True(ownGuess >= 0 && fromApp > ownGuess, "the app's choice must override the browser guess");
        Assert.True(hashOverride > fromApp, "the manual #usd switch still wins");
    }
}
