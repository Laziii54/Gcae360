using CarScanner.Services;
using CarScanner.ViewModels;
using CarScanner.Views;
using CarScanner.Services.Localization;
using CarScanner.VinCheck.Views;

namespace CarScanner;



public partial class AppShell : Shell
{
    private readonly ProService _pro;
    private bool _allowVerifiedProNavigation;

    public AppShell(ProService pro, IBluetoothService bluetooth, LocalizationService localization, VehicleContextService vehicleContext)
    {
        InitializeComponent();
        _pro = pro;
        BindingContext = new ShellStatusViewModel(pro, bluetooth, vehicleContext, localization);
        Navigating += OnNavigating;
        Navigated += (_, __) =>
        {
            _navigationStartedAt = DateTime.MinValue;
            try
            {
                // Theme once per navigation (cheap: skipped when unchanged);
                // ApplyCurrentPage only translates texts.
                ThemeService.Apply();
                localization.ApplyCurrentPage();

                if (CurrentPage != null)
                {
                    // Home refreshes its connection summary / VIN itself in
                    // HomePage.OnAppearing; doing it here too ran it twice.
                    _ = FadeInCurrentPageAsync(CurrentPage);
                }
            }
            catch (Exception navigatedException)
            {
                CarScanner.Services.CommandErrors.Report(navigatedException, "AppShell.Navigated");
            }
        };
        if (Application.Current != null) Application.Current.RequestedThemeChanged += (_, __) => MainThread.BeginInvokeOnMainThread(() => { if (CurrentPage != null) ThemeService.Apply(); });
        Routing.RegisterRoute(nameof(BluetoothPage), typeof(BluetoothPage));
        Routing.RegisterRoute(nameof(LiveDataPage), typeof(LiveDataPage));
        Routing.RegisterRoute(nameof(HistoryPage), typeof(HistoryPage));
        Routing.RegisterRoute(nameof(ResetRecorderPage), typeof(ResetRecorderPage));
        Routing.RegisterRoute(nameof(PassiveCanPage), typeof(PassiveCanPage));
        Routing.RegisterRoute(nameof(SettingsPage), typeof(SettingsPage));
        Routing.RegisterRoute(nameof(SensorsPage), typeof(SensorsPage));
        Routing.RegisterRoute(nameof(EmissionsPage), typeof(EmissionsPage));
        Routing.RegisterRoute(nameof(TechnicalInspectionPage), typeof(TechnicalInspectionPage));
        Routing.RegisterRoute(nameof(VehicleHealthPage), typeof(VehicleHealthPage));
        Routing.RegisterRoute(nameof(BatteryPage), typeof(BatteryPage));
        Routing.RegisterRoute(nameof(HybridHealthPage), typeof(HybridHealthPage));
        Routing.RegisterRoute(nameof(MaintenancePartPage), typeof(MaintenancePartPage));
        Routing.RegisterRoute(nameof(MaintenanceSetupPage), typeof(MaintenanceSetupPage));
        Routing.RegisterRoute(nameof(AdapterCenterPage), typeof(AdapterCenterPage));
        Routing.RegisterRoute(nameof(EcuIdentifiersPage), typeof(EcuIdentifiersPage));
        Routing.RegisterRoute(nameof(MileagePage), typeof(MileagePage));
        Routing.RegisterRoute(nameof(DiagnosticReportPage), typeof(DiagnosticReportPage));
        Routing.RegisterRoute(nameof(QrReportPage), typeof(QrReportPage));
        Routing.RegisterRoute(nameof(ProPage), typeof(ProPage));
        Routing.RegisterRoute(nameof(AiPage), typeof(AiPage));
        Routing.RegisterRoute(nameof(FuelPage), typeof(FuelPage));
        Routing.RegisterRoute(nameof(GraphStudioPage), typeof(GraphStudioPage));
        Routing.RegisterRoute(nameof(CodingPage), typeof(CodingPage));
        Routing.RegisterRoute(nameof(VehicleReportPage), typeof(VehicleReportPage));
        Routing.RegisterRoute(nameof(GraphChannelsPage), typeof(GraphChannelsPage));
        Routing.RegisterRoute(nameof(ServicePage), typeof(ServicePage));
        Routing.RegisterRoute(nameof(RepairCostPage), typeof(RepairCostPage));
        Routing.RegisterRoute(nameof(ModuleScanPage), typeof(ModuleScanPage));
        Routing.RegisterRoute(nameof(ModuleLiveDataPage), typeof(ModuleLiveDataPage));
        Routing.RegisterRoute(nameof(SensorGraphPage), typeof(SensorGraphPage));
        Routing.RegisterRoute(nameof(PrePurchasePage), typeof(PrePurchasePage));
        Routing.RegisterRoute(nameof(PrePurchaseAiPage), typeof(PrePurchaseAiPage));
        Routing.RegisterRoute(nameof(FreezeFramePage), typeof(FreezeFramePage));
        Routing.RegisterRoute(nameof(CapabilityCenterPage), typeof(CapabilityCenterPage));
        Routing.RegisterRoute(nameof(Mode05Page), typeof(Mode05Page));
        Routing.RegisterRoute(nameof(Mode06Page), typeof(Mode06Page));
        Routing.RegisterRoute(nameof(ContactPage), typeof(ContactPage));
        Routing.RegisterRoute(nameof(VehicleBrandSelectionPage), typeof(VehicleBrandSelectionPage));
        Routing.RegisterRoute(nameof(AccelerationHistoryPage), typeof(AccelerationHistoryPage));
        Routing.RegisterRoute(nameof(AccelerationLeaderboardPage), typeof(AccelerationLeaderboardPage));
        Routing.RegisterRoute(nameof(AccelerationPage), typeof(AccelerationPage));
        Routing.RegisterRoute(nameof(PerformanceVideoPage), typeof(PerformanceVideoPage));
        Routing.RegisterRoute(nameof(VinLookupPage), typeof(VinLookupPage));
        Routing.RegisterRoute(nameof(VinReportPage), typeof(VinReportPage));
        Routing.RegisterRoute(nameof(VinHistoryPage), typeof(VinHistoryPage));
        Routing.RegisterRoute(nameof(VinPhotoGalleryPage), typeof(VinPhotoGalleryPage));
        Routing.RegisterRoute(nameof(VinScanPage), typeof(VinScanPage));
        Routing.RegisterRoute(nameof(AccountPage), typeof(AccountPage));
        Routing.RegisterRoute(nameof(VehicleJournalPage), typeof(VehicleJournalPage));
        localization.Apply(this);


    }

    /// <summary>
    /// Home is the root screen now, so Android back on it closes the app like any
    /// other root page — it no longer bounces to a "choose OBD / VIN" screen that
    /// is out of the flow. Anywhere deeper, the platform pops the stack as usual.
    /// </summary>
    protected override bool OnBackButtonPressed() => base.OnBackButtonPressed();

    // Back button / swipe / tab taps do not go through SafeNavigation. A second one while the first is still being
    // built is dropped (for at most this long), so two overlapping navigations cannot leave a blank white page.
    private static readonly TimeSpan OverlapWindow = TimeSpan.FromMilliseconds(900);
    private DateTime _navigationStartedAt = DateTime.MinValue;

    private void OnNavigating(object? sender, ShellNavigatingEventArgs e)
    {
        var destination = e.Target.Location.OriginalString;

        if (_allowVerifiedProNavigation)
        {
            _allowVerifiedProNavigation = false;
            _navigationStartedAt = DateTime.UtcNow;
            return;
        }

        if (e.CanCancel && DateTime.UtcNow - _navigationStartedAt < OverlapWindow)
        {
            e.Cancel();
            return;
        }

        _navigationStartedAt = DateTime.UtcNow;

        if (!e.CanCancel || !IsProFeatureRoute(destination))
            return;

        // Cancel before MAUI creates the requested page. This protects direct
        // route navigation as well as buttons on the home screen.
        e.Cancel();
        _ = ContinueToProFeatureAsync(destination);
    }

    private async Task ContinueToProFeatureAsync(string destination)
    {
        if (await _pro.EnsureProAsync())
        {
            _allowVerifiedProNavigation = true;
            await GoToAsync(destination);
            return;
        }

        var openActivation = await this.DisplayAlertLocalizedAsync(
            CarScanner.Services.Localization.LocalizationService.T("PRO ფუნქცია"),
            CarScanner.Services.Localization.LocalizationService.T("ეს შესაძლებლობა ხელმისაწვდომია მხოლოდ აქტიური PRO ვერსიით."),
            CarScanner.Services.Localization.LocalizationService.T("გააქტიურება"),
            CarScanner.Services.Localization.LocalizationService.T("ახლა არა"));

        if (openActivation)
            await GoToAsync(nameof(ProPage));
    }

    /// <summary>
    /// Routes whose whole purpose is a PRO feature, so navigating to them is
    /// refused before the page is even created. Pages that mix free and PRO
    /// content (module live data, ECU identifiers, hybrid health, pre-purchase
    /// inspection) are gated on their start button instead.
    ///
    /// FREE BY PRODUCT DECISION — never add these here:
    ///   MileagePage            original mileage discovery is free
    ///   ServicePage            service procedures are free
    ///   ModuleScanPage         trouble code scan / DTC clearing is free
    ///   (oil life 100% / 50%)  stays available under the existing compatibility rules
    /// </summary>
    private static bool IsProFeatureRoute(string route) =>
        route.Contains(nameof(AiPage), StringComparison.Ordinal)
        || route.Contains(nameof(FuelPage), StringComparison.Ordinal)
        || route.Contains(nameof(DiagnosticReportPage), StringComparison.Ordinal)
        || route.Contains(nameof(CodingPage), StringComparison.Ordinal);

    // No fade any more. Shell raises Navigated when the page is already on screen, so hiding it here (Opacity = 0) and
    // fading it back made every page change flash blank ("the page refreshes"), and when the UI thread was busy with the
    // next page the animation stalled and the page stayed blank (white screen). The name stays (a test anchors on it);
    // all this does now is make sure the page is visible.
    private static async Task FadeInCurrentPageAsync(Page page)
    {
        page.Opacity = 1;
        await Task.CompletedTask;
    }
}
