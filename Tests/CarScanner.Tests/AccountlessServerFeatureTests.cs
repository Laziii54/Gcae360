using System.Text.RegularExpressions;

namespace CarScanner.Tests;

/// <summary>
/// Release 1.1.4: what a person paid for must switch on.
///
/// A plan bought in the App Store without an OBD360 account lives on an <c>anon:</c> owner, not on an account.
/// The local PRO screens read the app's signed token, but the AI and the VIN history are checked on the server,
/// and the server used to look at the account only — so an iOS buyer paid and then met a locked AI / VIN. These
/// tests pin the wiring on both sides (the app sends its accountless session, the server honours it), the
/// settling of website payments that were made but never applied, and the diagnostics that no longer leak.
/// </summary>
public sealed class AccountlessServerFeatureTests
{
    private static string Root()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "CarScanner.csproj")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("repository root not found");
    }

    private static string Read(params string[] path) =>
        File.ReadAllText(Path.Combine(new[] { Root() }.Concat(path).ToArray())).Replace("\r\n", "\n");

    private static string Program() => Read("Backend", "CarScanner.Api", "Program.cs");

    /// <summary>The source of one route's handler: from its path string up to the next route.</summary>
    private static string Route(string program, string path)
    {
        var at = program.IndexOf("\"" + path + "\"", StringComparison.Ordinal);
        Assert.True(at >= 0, path + " not found");
        var rest = program[at..];
        var next = Regex.Match(rest[10..], @"\napp\.Map(Get|Post|Delete|Put)\(");
        return next.Success ? rest[..(next.Index + 10)] : rest;
    }

    private static string Between(string text, string from, string to)
    {
        var start = text.IndexOf(from, StringComparison.Ordinal);
        Assert.True(start >= 0, from + " not found");
        var end = text.IndexOf(to, start + from.Length, StringComparison.Ordinal);
        Assert.True(end > start, to + " not found after " + from);
        return text[start..end];
    }

    [Fact]
    public void TheAiHandler_HonoursTheAccountlessSession_NotOnlyTheAccount()
    {
        var program = Program();
        var ai = Between(program, "static async Task<IResult> GenerateGeminiAsync", "// VIN REPORT");

        Assert.Contains("X-GCS-Anon-Token", ai);
        Assert.Contains("ResolveAnonymousOwnerAsync", ai);
        Assert.Contains("GetCombinedAccessAsync(account?.AccountId, anonymousOwner", ai);

        // Nobody identified at all is still refused exactly as before.
        Assert.Contains("if (account is null && anonymousOwner is null)", ai);
        Assert.Contains("return SessionExpired();", ai);
    }

    [Fact]
    public void TheVinQuotaAndReport_HonourTheAccountlessSession()
    {
        var program = Program();

        var quota = Route(program, "/api/vin/quota");
        Assert.Contains("X-GCS-Anon-Token", quota);
        Assert.Contains("GetCombinedAccessAsync(account?.AccountId, anonymousOwner", quota);

        var report = Between(program, "static async Task<IResult> BuildVinReportAsync", "/// <summary>");
        Assert.Contains("X-GCS-Anon-Token", report);
        Assert.Contains("GetCombinedAccessAsync(account?.AccountId, anonymousOwner", report);

        // Opening the history needs an identity: an account or an accountless plan, never neither.
        Assert.Contains("if (account is null && anonymousOwner is null && unlock)", report);
    }

    [Fact]
    public void TheApp_SendsItsAccountlessSession_OnlyWithTheRequestsWhoseServerSideChecksThePlan()
    {
        var accountService = Read("Services", "AccountService.cs");
        Assert.Contains("bool includeStoreSession = false", accountService);
        Assert.Contains("\"X-GCS-Anon-Token\"", accountService);

        var ai = Read("AI", "AiDiagnosticService.cs");
        Assert.Contains("includeStoreSession: true", ai);

        var vin = Read("VinCheck", "Services", "VinServices.cs");
        Assert.Equal(2, Regex.Matches(vin, "includeStoreSession: true").Count); // quota + report/unlock

        // Everything else keeps asking with the account only: the session token is opt-in.
        var optIns = 0;
        foreach (var file in Directory.EnumerateFiles(Root(), "*.cs", SearchOption.AllDirectories))
        {
            // Judged by the path inside the repository, so a checkout folder that happens to be called "Tests"
            // or "bin" cannot hide the sources.
            var segments = Path.GetRelativePath(Root(), file).Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (segments.Contains("obj") || segments.Contains("bin") || segments[0] == "Tests")
                continue;

            optIns += Regex.Matches(File.ReadAllText(file), @"includeStoreSession:\s*true").Count;
        }

        Assert.Equal(3, optIns);
    }

    [Fact]
    public void AWebsitePayment_ThatWasMadeButNeverApplied_IsSettledWhenTheAppAsksForItsPlan()
    {
        var route = Route(Program(), "/api/entitlements/{userId}");

        Assert.Contains("ListUnsettledOrderIdsAsync", route);
        Assert.Contains("payments.RefreshAsync(", route);   // the bank is asked first, nothing is granted from the list
        Assert.Contains("ApplyWebOrderAsync(", route);

        // Settling must happen before the plan is read, and a bank outage must never break the answer.
        Assert.True(
            route.IndexOf("ListUnsettledOrderIdsAsync", StringComparison.Ordinal) <
            route.IndexOf("GetAccessAsync(", StringComparison.Ordinal));
        Assert.Contains("catch (Exception ex) when (!ct.IsCancellationRequested)", route);

        // Reading from the bank is time-limited (a slow bank must not hold the answer back), but granting the
        // plan uses the request's own token, so it is never cut off half way.
        Assert.Contains("CancelAfter(TimeSpan.FromSeconds(6))", route);
        Assert.Contains("payments.RefreshAsync(unsettledId, settleLimit.Token)", route);
        Assert.Contains("ApplyWebOrderAsync(unsettled, store, quotas, payments, ct)", route);
    }

    [Fact]
    public void TheKeyEndpoint_ShowsTheHostDiagnostics_OnlyWithTheOperatorsToken()
    {
        var route = Route(Program(), "/api/entitlements/key");

        Assert.Contains("HasDiagnosticToken(http)", route);
        Assert.DoesNotContain("probe = CryptoProbe.Run()", route);
        Assert.DoesNotContain("reason = tokens.FailureReason", route);
        Assert.Contains("diagnostics ? tokens.FailureReason : null", route);
    }

    [Fact]
    public void TheAndroidManageLink_PointsToTheWebsitePage_NotToAGooglePlaySubscriptionThatDoesNotExist()
    {
        var links = Read("Services", "StoreLinks.cs");

        Assert.Contains("Website + \"/account/subscription\"", links);
        Assert.DoesNotContain("play.google.com/store/account/subscriptions", links);
        Assert.Contains("https://apps.apple.com/account/subscriptions", links);
    }

    [Fact]
    public void LeavingForTheWebsiteToPay_MakesTheNextResumeReadThePlanAtOnce()
    {
        var purchase = Read("Services", "PurchaseService.cs");
        Assert.Contains("public void RequestImmediateSynchronization()", purchase);
        Assert.Contains("_lastAutomaticSynchronization = DateTimeOffset.MinValue;", purchase);

        var pro = Read("ViewModels", "AdvancedViewModels.cs");
        var launches = Regex.Matches(pro, @"_purchase\.RequestImmediateSynchronization\(\);\s*await StoreLinks\.OpenAsync\(StoreLinks\.ProUrlFor");
        Assert.Equal(2, launches.Count); // the plan button and the pack button
    }
}
