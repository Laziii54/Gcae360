namespace CarScanner.Services;

/// <summary>
/// Builds the CarView 3D link. The viewer is vehicle-type aware, so the app
/// should tell it what the car runs on: a diesel DPF and a petrol catalytic
/// converter are not in the same place. An unknown fuel type is left out on
/// purpose — the page then says "type not specified" instead of pretending
/// every car is a petrol sedan.
/// </summary>
public static class CarViewLink
{
    /// <summary>Preview path while /carview/ still serves the old page.</summary>
    public const string BaseUrl = "https://obd360.ge/carview-next/";

    /// <summary>The viewer's fuel codes, in the same order the page lists them.</summary>
    public static readonly string[] Fuels = ["petrol", "diesel", "hybrid", "phev", "ev", "cng", "lpg"];

    public static string Build(string code, string? fuelType, string? body = null)
    {
        var query = new List<string> { "code=" + Uri.EscapeDataString(code.Trim()) };

        if (MapFuel(fuelType) is { } fuel)
            query.Add("fuel=" + fuel);

        if (!string.IsNullOrWhiteSpace(body))
            query.Add("body=" + Uri.EscapeDataString(body.Trim().ToLowerInvariant()));

        return BaseUrl + "?" + string.Join("&", query);
    }

    /// <summary>
    /// Maps the app's free-text fuel value ("Diesel", "Plug-in Hybrid", …) to the
    /// viewer's code, or null when it is unknown.
    /// </summary>
    public static string? MapFuel(string? fuelType)
    {
        if (string.IsNullOrWhiteSpace(fuelType))
            return null;

        var value = fuelType.Trim().ToLowerInvariant();

        // Order matters: "plug-in hybrid" contains "hybrid", "electric" wins over "hybrid".
        if (value.Contains("plug") || value.Contains("phev"))
            return "phev";
        if (value.Contains("electric") || value == "ev" || value.Contains("bev"))
            return "ev";
        if (value.Contains("hybrid") || value.Contains("hev"))
            return "hybrid";
        if (value.Contains("diesel"))
            return "diesel";
        if (value.Contains("cng") || value.Contains("natural gas") || value.Contains("methane"))
            return "cng";
        if (value.Contains("lpg") || value.Contains("autogas") || value.Contains("propane"))
            return "lpg";
        if (value.Contains("petrol") || value.Contains("gasoline") || value.Contains("benzine") || value.Contains("benzin"))
            return "petrol";

        return null;
    }
}
