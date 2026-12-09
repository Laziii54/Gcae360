namespace CarScanner.Services;

/// <summary>
/// Builds the web-search link behind the "look this code up" chip on the fault list. It only hands the system browser a
/// search for "make model code DTC": the app sends nothing to its own server when the chip is tapped, and what the person
/// finds is the person's to judge (it is not written into the catalog).
/// The make and model come from the vehicle the scan read. A value the car did not report ("Unknown", empty) is left out
/// instead of being searched for.
/// </summary>
public static class CodeSearchLink
{
    public const string BaseUrl = "https://www.google.com/search?q=";

    public static string Build(string? make, string? model, string code)
    {
        var words = new List<string>();

        if (Usable(make))
            words.Add(make!.Trim());

        // A model that already starts with the make ("Toyota Prius" under make "Toyota") would repeat it.
        if (Usable(model) && !(Usable(make) && model!.Trim().StartsWith(make!.Trim(), StringComparison.OrdinalIgnoreCase)))
            words.Add(model!.Trim());

        words.Add(code.Trim().ToUpperInvariant());
        words.Add("DTC");

        return BaseUrl + Uri.EscapeDataString(string.Join(' ', words));
    }

    private static bool Usable(string? value) =>
        !string.IsNullOrWhiteSpace(value) &&
        !value.Trim().Equals("Unknown", StringComparison.OrdinalIgnoreCase) &&
        !value.Trim().Equals("N/A", StringComparison.OrdinalIgnoreCase);
}
