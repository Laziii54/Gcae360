using System.Text.RegularExpressions;

namespace CarScanner.Services.DataCollection;

/// <summary>One line of the demand list: a trouble code the catalog does not know, and the make and model it was seen on.</summary>
public sealed record UnknownCodeItem(string Code, string Make, string Model);

/// <summary>
/// What the app may tell the server about codes that are not in its catalog: the code, the make and the model, and
/// nothing else (no VIN, no meaning, no free text). The same rules are checked again on the server; this is the first
/// line, so that nothing doubtful ever leaves the phone.
/// </summary>
public static class UnknownCodePayload
{
    public const int MaxPerBatch = 30;

    // System letter, second digit 0-3 (SAE J2012), then three hex digits: "P1E00", "B1A22", "U0100".
    private static readonly Regex CodePattern = new("^[PBCU][0-3][0-9A-F]{3}$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static string? NormalizeCode(string? value)
    {
        var code = (value ?? string.Empty).Trim().ToUpperInvariant();
        return CodePattern.IsMatch(code) ? code : null;
    }

    /// <summary>The trimmed make or model, or null when the car did not report one ("Unknown", "N/A", empty) or the text
    /// looks like a VIN.</summary>
    public static string? UsableText(string? value)
    {
        var text = (value ?? string.Empty).Trim();
        if (text.Length == 0 ||
            text.Equals("Unknown", StringComparison.OrdinalIgnoreCase) ||
            text.Equals("N/A", StringComparison.OrdinalIgnoreCase) ||
            CollectionSanitizer.LooksLikeVin(text))
            return null;

        return text;
    }

    /// <summary>
    /// The lines to send for one scan. A car without a known make sends nothing (a code with no make is not a useful
    /// demand line). <paramref name="alreadySent"/> remembers what this run of the app already reported, so scanning
    /// again does not repeat the same lines; it is updated here.
    /// </summary>
    public static IReadOnlyList<UnknownCodeItem> Build(IEnumerable<string?> codes, string? make, string? model, ISet<string>? alreadySent = null)
    {
        var cleanMake = UsableText(make);
        if (cleanMake is null)
            return Array.Empty<UnknownCodeItem>();

        var cleanModel = UsableText(model) ?? string.Empty;
        var items = new List<UnknownCodeItem>();

        foreach (var raw in codes)
        {
            var code = NormalizeCode(raw);
            if (code is null)
                continue;

            var key = $"{code}|{cleanMake.ToUpperInvariant()}|{cleanModel.ToUpperInvariant()}";
            if (alreadySent is not null && !alreadySent.Add(key))
                continue;

            items.Add(new UnknownCodeItem(code, cleanMake, cleanModel));
            if (items.Count == MaxPerBatch)
                break;
        }

        return items;
    }
}
