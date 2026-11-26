namespace CarScanner.Services;

public static class StoreLinks
{
    /// <summary>The public website (privacy policy, terms, support). The API the app calls is configured separately in AIConfig.</summary>
    public const string Website = "https://obd360.ge";

    public const string PrivacyPolicyUrl = Website + "/privacy-policy";
    public const string TermsOfUseUrl = Website + "/terms-of-use";
    public const string SupportUrl = Website + "/support";
    public const string ProUrl = Website + "/pro";

    /// <summary>
    /// /pro with the signed-in e-mail pre-filled, so only the code is left to
    /// request. <paramref name="fromAndroidApp"/> adds the "source=android"
    /// marker: the website then offers the monthly plans only, because it is
    /// the Android app's own checkout and the mobile flow never sells a year.
    /// Nothing secret is ever put in this URL.
    /// </summary>
    public static string ProUrlFor(string? email, bool fromAndroidApp = false)
    {
        var query = new List<string>();

        if (!string.IsNullOrWhiteSpace(email))
            query.Add("email=" + Uri.EscapeDataString(email));

        if (fromAndroidApp)
        {
            query.Add("source=android");

            // The price the app showed is the price the website must charge: the website would otherwise
            // decide on its own (browser time zone / language) and could disagree with the app.
            query.Add("cur=" + (WebsiteCurrency() == "USD" ? "usd" : "gel"));
        }

        return query.Count == 0
            ? ProUrl
            : ProUrl + "?" + string.Join("&", query);
    }

    /// <summary>
    /// iOS: the App Store's subscription list. Android: the website's "My subscription" page, because Android
    /// plans are paid on obd360.ge (there is no Google Play subscription to manage).
    /// </summary>
    public static string ManageSubscriptionUrl => DeviceInfo.Platform == DevicePlatform.iOS
        ? "https://apps.apple.com/account/subscriptions"
        : Website + "/account/subscription";

    /// <summary>
    /// The currency the website charges this person in: lari for Georgia, US dollars everywhere else. Georgia
    /// means the device is in the Tbilisi time zone or the Georgian region, or the app is used in Georgian
    /// (the website applies the same idea to the browser). Used for the prices the Android app shows AND passed
    /// to the website, so the two can never disagree.
    /// </summary>
    public static string WebsiteCurrency()
    {
        try
        {
            if (Localization.LanguageCatalog.Current.Code == "ka")
                return "GEL";

            if (TimeZoneInfo.Local.Id.Contains("Tbilisi", StringComparison.OrdinalIgnoreCase))
                return "GEL";

            return string.Equals(
                System.Globalization.RegionInfo.CurrentRegion.TwoLetterISORegionName,
                "GE",
                StringComparison.OrdinalIgnoreCase)
                ? "GEL"
                : "USD";
        }
        catch
        {
            return "GEL";
        }
    }

    public static Task OpenAsync(string url) => Launcher.Default.OpenAsync(url);
}
