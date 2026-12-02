namespace CarScanner.Api.Services;

/// <summary>
/// Every product sold in the app. Subscriptions unlock features; the
/// one-time VIN products add report credits that never expire.
/// </summary>
public static class ProductCatalog
{
    // Subscriptions — monthly.
    public const string ObdMonthly = "com.georgiancarscanner.pro.monthly";
    public const string VinMonthly = "com.georgiancarscanner.vin.monthly";
    public const string FullMonthly = "com.georgiancarscanner.full.monthly";

    // Subscriptions — yearly (website only for now; not yet created as App
    // Store / Play Store products — see StoreRelease notes before selling
    // these through the native stores).
    public const string ObdYearly = "com.georgiancarscanner.pro.yearly";
    public const string VinYearly = "com.georgiancarscanner.vin.yearly";
    public const string FullYearly = "com.georgiancarscanner.full.yearly";

    // One-time VIN credits.
    public const string VinPack5 = "com.georgiancarscanner.vin.pack5";
    public const string VinPack10 = "com.georgiancarscanner.vin.pack10";
    public const string VinSingle = "com.georgiancarscanner.vin.single";

    /// <summary>VIN reports included in one month of VIN PRO / Full PRO.</summary>
    public const int VinMonthlyQuota = 10;

    /// <summary>Days one purchase of this subscription covers (web: 30 for monthly, 365 for yearly).</summary>
    public const int MonthlyPeriodDays = 30;
    public const int YearlyPeriodDays = 365;

    public static bool IsSubscription(string? productId) =>
        productId is ObdMonthly or VinMonthly or FullMonthly or ObdYearly or VinYearly or FullYearly;

    public static bool IsYearly(string? productId) =>
        productId is ObdYearly or VinYearly or FullYearly;

    /// <summary>Days of access one purchase of this subscription grants. 0 for a non-subscription product.</summary>
    public static int PeriodDaysFor(string? productId) =>
        IsSubscription(productId) ? (IsYearly(productId) ? YearlyPeriodDays : MonthlyPeriodDays) : 0;

    public static bool IsConsumable(string? productId) =>
        productId is VinPack5 or VinPack10 or VinSingle;

    public static bool IsKnown(string? productId) =>
        IsSubscription(productId) || IsConsumable(productId);

    /// <summary>Credits added by a one-time product.</summary>
    public static int CreditsFor(string? productId) => productId switch
    {
        VinPack5 => 5,
        VinPack10 => 10,
        VinSingle => 1,
        _ => 0
    };

    /// <summary>Packs are sold only to VIN / Full subscribers.</summary>
    public static bool RequiresVinSubscription(string? productId) =>
        productId is VinPack5 or VinPack10;

    /// <summary>
    /// True when the account already has every kind of access this subscription would grant, so a new
    /// payment would only buy time it already has. A plan that adds something new (for example Full PRO for
    /// an OBD-only account) is not covered. One-time packs are never covered.
    /// </summary>
    public static bool IsAlreadyCovered(string? productId, AccessInfo access) =>
        IsSubscription(productId) &&
        (!GrantsObd(productId, null) || access.HasObd) &&
        (!GrantsVin(productId, null) || access.HasVin);

    /// <summary>
    /// When the access that makes <paramref name="productId"/> redundant ends: the earliest end date of the
    /// parts the plan would grant, or null when no end date is known.
    /// </summary>
    public static DateTimeOffset? CoveredUntil(string? productId, AccessInfo access)
    {
        DateTimeOffset? until = null;
        if (GrantsObd(productId, null) && access.ObdExpiresAt is { } obdEnd)
            until = obdEnd;
        if (GrantsVin(productId, null) && access.VinExpiresAt is { } vinEnd)
            until = until is { } current && current < vinEnd ? current : vinEnd;
        return until;
    }

    public static bool GrantsObd(string? productId, string? source) =>
        IsPromo(source) || productId is ObdMonthly or FullMonthly or ObdYearly or FullYearly;

    public static bool GrantsVin(string? productId, string? source) =>
        IsPromo(source) || productId is VinMonthly or FullMonthly or VinYearly or FullYearly;

    private static bool IsPromo(string? source) =>
        string.Equals(source, "promo", StringComparison.OrdinalIgnoreCase);
}

/// <summary>What the account can use right now.</summary>
public sealed record AccessInfo(
    bool HasObd,
    bool HasVin,
    string Tier,
    DateTimeOffset? ObdExpiresAt,
    DateTimeOffset? VinExpiresAt)
{
    public static AccessInfo None { get; } = new(false, false, "none", null, null);
}
