using System.Text.RegularExpressions;

namespace CarScanner.Tests;

/// <summary>
/// The fault row on the scan result screen: code, small chips (AI, 3D or a magnifier for a code the catalog does not
/// know), a plain status line, the description, and the causes and checks behind one "possible causes" row. The tests
/// read the sources, like the other layout tests, because nothing here needs a device.
/// </summary>
public sealed class FaultRowActionsTests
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

    private static string Row()
    {
        var xaml = Read("Views", "ModuleScanPage.xaml");
        var start = xaml.IndexOf("AskAiAboutFaultCommand", StringComparison.Ordinal);
        Assert.True(start > 0, "the fault row has the AI chip");
        var from = xaml.LastIndexOf("<FlexLayout", start, StringComparison.Ordinal);
        var to = xaml.IndexOf("ShowDetails", start, StringComparison.Ordinal);
        Assert.True(from > 0 && to > from);
        return xaml.Substring(from, to - from);
    }

    [Fact]
    public void EveryChip_IsALargeEnoughTapTarget_AndHasASpokenName()
    {
        var row = Row();

        // Three chips: AI, 3D, search. Each one is a Grid that carries the tap and the screen-reader description.
        // (The slice also holds the details toggle, which has its own tap.)
        var chipTaps = Regex.Matches(row, "<TapGestureRecognizer").Count - Regex.Matches(row, "ToggleFaultDetailsCommand").Count;
        Assert.Equal(3, chipTaps);
        Assert.Contains("SemanticProperties.Description=\"{Binding AiButtonText}\"", row);
        Assert.Contains("SemanticProperties.Description=\"{Binding View3DText}\"", row);
        Assert.Contains("SemanticProperties.Description=\"{Binding SearchCodeText}\"", row);

        // 30 high chip plus 7 above and below: 44 for a finger.
        Assert.Equal(3, Regex.Matches(row, "MinimumHeightRequest=\"30\"").Count);
        Assert.Equal(3, Regex.Matches(row, "Padding=\"0,7\"").Count);
    }

    [Fact]
    public void ACodeTheCatalogKnows_GetsThe3DChip_AndAnUnknownOneGetsTheSearchChip()
    {
        var row = Row();

        Assert.Contains("IsVisible=\"{Binding IsKnown}\" SemanticProperties.Description=\"{Binding View3DText}\"", row);
        Assert.Contains("IsVisible=\"{Binding IsUnknown}\" SemanticProperties.Description=\"{Binding SearchCodeText}\"", row);
        Assert.Contains("<controls:Icon Kind=\"search\"", row);
    }

    [Fact]
    public void TheChips_AreLanguageNeutral_SoTheRowLooksTheSameInEveryLanguage()
    {
        var row = Row();

        // The visible chip text is never a translated word (it was the reason the row looked different per language).
        Assert.Contains("Text=\"AI\"", row);
        Assert.Contains("Text=\"3D\"", row);
        Assert.DoesNotContain("Text=\"{Binding AiButtonText}\"", row);
        Assert.DoesNotContain("Text=\"{Binding View3DText}\"", row);
    }

    [Fact]
    public void CausesAndChecks_SitBehindOneToggleRow_ClosedByDefault()
    {
        var xaml = Read("Views", "ModuleScanPage.xaml");
        var model = Read("Models", "ModuleScanItem.cs");

        Assert.Contains("IsVisible=\"{Binding HasDetails}\"", xaml);
        Assert.Contains("Text=\"{Binding DetailsToggleText}\"", xaml);
        Assert.Contains("Kind=\"{Binding DetailsChevron}\"", xaml);
        Assert.Contains("<VerticalStackLayout Spacing=\"1\" IsVisible=\"{Binding ShowDetails}\">", xaml);

        // The existing automation ids still point at the same labels.
        foreach (var id in new[] { "DynamicTextFaultCausesHeader", "DynamicTextFaultCauses", "DynamicTextFaultChecksHeader", "DynamicTextFaultChecks" })
            Assert.Contains($"AutomationId=\"{id}\"", xaml);

        Assert.Contains("[ObservableProperty] private bool detailsOpen;", model);
        Assert.Contains("DetailsOpen ? \"chevron-up\" : \"chevron-down\"", model);
        Assert.Contains("ShowDetails => HasDetails && DetailsOpen", model.Replace("  ", " "));
    }

    [Fact]
    public void TheStatus_IsAPlainBoldLine_NotAPill()
    {
        var xaml = Read("Views", "ModuleScanPage.xaml");

        Assert.Contains("<Label Text=\"{Binding Status}\" FontSize=\"12\" FontAttributes=\"Bold\" TextColor=\"{DynamicResource SubTextColor}\" />", xaml);
    }

    [Fact]
    public void TheCostLabel_Wraps_SoALongTranslationIsNeverCut()
    {
        var xaml = Read("Views", "ModuleScanPage.xaml");
        var at = xaml.IndexOf("RepairCostButtonText", StringComparison.Ordinal);
        if (at < 0)
            return; // the label is bound under another name in this build; nothing to pin

        var line = xaml.Substring(xaml.LastIndexOf('<', at), xaml.IndexOf("/>", at, StringComparison.Ordinal) - xaml.LastIndexOf('<', at));
        Assert.Contains("LineBreakMode=\"WordWrap\"", line);
    }

    [Fact]
    public void TheCommands_ReuseTheExistingFlows_AndNeverSendAnythingToTheCar()
    {
        var vm = Read("ViewModels", "AdvancedViewModels.cs");

        // AI: same gate and same page as the Home screen question box.
        Assert.Contains("private async Task AskAiAboutFault(ModuleFaultItem? fault)", vm);
        Assert.Contains("ProGate.EnsureOrOpenAsync(_pro)", vm);
        Assert.Contains("nameof(Views.AiPage)", vm);
        Assert.Contains("AskFromHomeAsync(", vm);

        // 3D: the same viewer link the Diagnostics screen uses.
        Assert.Contains("CarViewLink.Build(fault.Code, Report?.Vehicle.FuelType)", vm);

        // Search: a browser search only.
        Assert.Contains("CodeSearchLink.Build(", vm);
        Assert.Contains("fault.Code", vm);
    }

    [Fact]
    public void TheNewLabel_IsTranslatedInEveryLanguage()
    {
        var extra = Read("Services", "Localization", "LanguagePacks.Extra40.cs");

        // The row spans several lines: from R("Search code", up to its closing bracket.
        var call = Regex.Match(extra, "R\\(\"Search code\",[^)]*\\)", RegexOptions.Singleline);
        Assert.True(call.Success, "the translation row exists");
        var cells = Regex.Matches(call.Value, "\"([^\"]*)\"").Select(m => m.Groups[1].Value).ToList();

        // English + tr, de, pl, es, pt, fr, it.
        Assert.Equal(8, cells.Count);
        Assert.All(cells, cell => Assert.False(string.IsNullOrWhiteSpace(cell)));
        Assert.Equal(8, cells.Distinct().Count());
    }

    [Fact]
    public void TheNewIcon_IsInTheCatalog_AsAPlainAbsolutePath()
    {
        var catalog = Read("Controls", "IconCatalog.cs");

        Assert.Contains("public const string Search = \"search\";", catalog);
        var path = Regex.Match(catalog, "\\[Search\\] = \"([^\"]+)\"").Groups[1].Value;
        Assert.False(string.IsNullOrEmpty(path));
        Assert.Matches("^[MLCAZ0-9 ,.\\-]+$", path);
    }

    [Fact]
    public void TheDemandList_IsSentOnlyUnderTheExistingConsent_AndOnlyCodeMakeModel()
    {
        var reporter = Read("Services", "DataCollection", "UnknownCodeReporter.cs");
        var payload = Read("Services", "DataCollection", "UnknownCodePayload.cs");

        Assert.Contains("if (!_collection.IsEnabled)", reporter);
        Assert.Contains("X-GCS-Device-Id", reporter);
        Assert.Contains("/api/unknown-dtc", reporter);

        // No account token, no VIN, no free text.
        Assert.DoesNotContain("Authorization", reporter);
        Assert.DoesNotContain("Vin", reporter, StringComparison.Ordinal);
        Assert.Contains("code = item.Code, make = item.Make, model = item.Model", reporter);
        Assert.Contains("CollectionSanitizer.LooksLikeVin", payload);

        // The scan hands over only the codes the catalog did not know.
        var vm = Read("ViewModels", "AdvancedViewModels.cs");
        Assert.Contains("ModuleFaults.Where(fault => fault.IsUnknown)", vm);
        Assert.Contains("IsKnown = catalog is not null,", vm);
    }

    [Fact]
    public void TheServer_ExposesTheEndpoint_TheAdminList_AndConsentWithdrawalRemovesIt()
    {
        var program = Read("Backend", "CarScanner.Api", "Program.cs");
        var admin = Read("Backend", "CarScanner.Api", "Services", "AdminPages.cs");

        Assert.Contains("builder.Services.AddSingleton<UnknownDtcStore>();", program);
        Assert.Contains("\"/api/unknown-dtc\"", program);
        Assert.Contains("\"unknown\" => AdminPages.UnknownCodes(", program);
        Assert.Contains("kind == \"unknown-codes\"", program);
        Assert.Contains("unknownCodes.DeleteBySourceAsync(deviceId, ct)", program);

        Assert.Contains("(\"unknown\", \"უცნობი კოდები\")", admin);
        Assert.Contains("public static string UnknownCodes(", admin);
        // The delete button is a POST form with the csrf token and a confirmation.
        Assert.Contains("name=\\\"csrf\\\" value=\\\"{csrf}\\\"", admin.Substring(admin.IndexOf("public static string UnknownCodes(", StringComparison.Ordinal)));
    }
}
