namespace CarScanner.Tests;

/// <summary>
/// Three things seen on a real phone on the trouble-code list:
///  • in Georgian the long "pending" badge squeezed the code into one letter per line;
///  • in German the Start Scan / Clear DTC Codes buttons and the "Unknown Diagnostic Trouble Code"
///    text stayed English.
/// The tests read the sources, like the other layout tests: nothing here needs a device.
/// </summary>
public sealed class FaultListPolishTests
{
    private static string Root()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "CarScanner.csproj")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("repository root not found");
    }

    private static string Read(params string[] parts) =>
        File.ReadAllText(Path.Combine(new[] { Root() }.Concat(parts).ToArray())).Replace("\r\n", "\n");

    private const string NotFoundSentence =
        "The description of this code was not found in the database (it may be a manufacturer-specific code).";

    [Fact]
    public void TheCodeColumn_IsAuto_SoALongBadgeCannotSqueezeIt()
    {
        var xaml = Read("Views", "ModuleScanPage.xaml");

        var codeLabel = xaml.IndexOf("Text=\"{Binding Code}\" Style=\"{StaticResource ReportCodeStyle}\"", StringComparison.Ordinal);
        Assert.True(codeLabel > 0, "the fault row still shows the code");

        // The grid that holds the code and the badge is the last Grid declaration before the code label.
        var gridStart = xaml.LastIndexOf("<Grid ColumnDefinitions=", codeLabel, StringComparison.Ordinal);
        Assert.True(gridStart > 0);
        var gridLine = xaml.Substring(gridStart, xaml.IndexOf('>', gridStart) - gridStart);
        Assert.Contains("ColumnDefinitions=\"Auto,*\"", gridLine);
        Assert.DoesNotContain("ColumnDefinitions=\"*,Auto\"", gridLine);

        var row = xaml.Substring(codeLabel, xaml.IndexOf("</Grid>", codeLabel, StringComparison.Ordinal) - codeLabel);
        Assert.Contains("LineBreakMode=\"NoWrap\"", row);          // the code never wraps
        Assert.Contains("HorizontalOptions=\"End\"", row);         // the badge sits at the right edge
        Assert.Contains("LineBreakMode=\"WordWrap\"", row);        // and wraps its own text instead
    }

    [Fact]
    public void TheScanButtons_GoThroughTranslate_ForEveryNonGeorgianLanguage()
    {
        var vm = Read("ViewModels", "AdvancedViewModels.cs");

        Assert.Contains("ScanButtonText = _localization.Translate(\"Start Scan\");", vm);
        Assert.Contains("ClearDtcButtonText = _localization.Translate(\"Clear DTC Codes\");", vm);

        // The old plain English literals are what stayed English in German.
        Assert.DoesNotContain("ScanButtonText = \"Start Scan\";", vm);
        Assert.DoesNotContain("ClearDtcButtonText = \"Clear DTC Codes\";", vm);
    }

    [Fact]
    public void ThoseTwoButtonTexts_HaveAGermanTranslation()
    {
        // Translate can only help when the pack knows the text.
        Assert.Contains("\"Clear DTC Codes\"] = \"DTC-Codes löschen\"", Read("Services", "Localization", "LanguagePacks.De.cs"));
        Assert.Contains("R(\"Start Scan\", \"Taramayı başlat\", \"Scan starten\"", Read("Services", "Localization", "LanguagePacks.Extra1.cs"));
    }

    [Fact]
    public void ACodeMissingFromTheCatalog_ShowsTheTranslatedNotFoundSentence_NotTheEnglishConstant()
    {
        var vm = Read("ViewModels", "AdvancedViewModels.cs");

        Assert.Contains("CarScanner.Services.OBD.DTCDecoder.UnknownCodeDescription", vm);
        Assert.Contains("_localization.Translate(\"" + NotFoundSentence + "\")", vm);

        // A description the decoder really knows must stay: only the "unknown" constant is replaced.
        Assert.Contains("code.Description)", vm);
    }

    [Fact]
    public void TheNotFoundSentence_IsTranslatedInEveryAddedLanguage()
    {
        var pack = Read("Services", "Localization", "LanguagePacks.Extra4.cs");
        var start = pack.IndexOf("R(\"" + NotFoundSentence + "\"", StringComparison.Ordinal);
        Assert.True(start >= 0, "the sentence needs a pack row");

        var rowEnd = pack.IndexOf("\"),", start, StringComparison.Ordinal);
        var row = pack.Substring(start, rowEnd - start);

        // English + tr, de, pl, es, pt, fr, it.
        Assert.Equal(8, row.Split("\", \"").Length);
        Assert.Contains("Die Beschreibung dieses Codes wurde in der Datenbank nicht gefunden", row);
    }

    [Fact]
    public void TheDecoderConstant_IsPublic_SoScreensCanRecogniseIt()
    {
        Assert.Contains(
            "public const string UnknownCodeDescription = \"Unknown Diagnostic Trouble Code\";",
            Read("Services", "OBD", "DTCDecoder.cs"));
    }
}
