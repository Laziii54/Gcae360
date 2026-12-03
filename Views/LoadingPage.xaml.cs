using CarScanner.Services.Localization;

namespace CarScanner.Views;

/// <summary>
/// Opening screen, the same as the website's: a tachometer-style ring fills around the logo. Its first frame is the system splash
/// (navy, white logo at the same size and place), so nothing jumps. The theme background then fades in over the navy, the ring fills
/// in the app's colours and everything fades out into the main page, which has the same background. The first launch plays it in
/// full, later launches a shorter version.
/// </summary>
public partial class LoadingPage : ContentPage
{
    private const string IntroShownKey = "loading_intro_shown_v1";

    // The splash colour (MauiSplashScreen Color in CarScanner.csproj).
    private static readonly Color SplashNavy = Color.FromArgb("#002B69");

    private readonly bool _dark;
    private readonly Color _pageBackground;

    public LoadingPage()
    {
        InitializeComponent();

        // ThemeService.Apply has already run (App constructor), so the theme resources and IsDark are current.
        _dark = ThemeService.IsDark;
        _pageBackground = ResolveColor("PageBg", _dark ? "#121416" : "#F4F5F3");
        var primary = ResolveColor("Primary", _dark ? "#4F82E8" : "#1D5BD6");
        var border = ResolveColor("BorderColor", _dark ? "#2C3036" : "#DCDFE3");
        var subText = ResolveColor("SubTextColor", _dark ? "#9AA1A9" : "#5D636B");

        Gauge.SetColors(track: border, fill: primary, tickMajor: subText, tickMinor: border);
        Word.TextColor = subText;
    }

    public async Task PlayAsync()
    {
        try
        {
            var firstLaunch = true;
            try
            {
                firstLaunch = !Preferences.Default.Get(IntroShownKey, false);
                if (firstLaunch)
                    Preferences.Default.Set(IntroShownKey, true);
            }
            catch
            {
                firstLaunch = false;
            }

            var backgroundMs = firstLaunch ? 320u : 200u;
            var fillMs = firstLaunch ? 1300u : 500u;
            var pulseMs = firstLaunch ? 300u : 160u;
            var exitMs = firstLaunch ? 250u : 140u;

            // 1) The theme background fades in over the splash navy. On the light theme the white logo changes to the dark one,
            //    which stays visible on a light background.
            var background = AnimateAsync(
                t =>
                {
                    var colour = Mix(SplashNavy, _pageBackground, t);
                    BackgroundColor = colour;
                    Root.BackgroundColor = colour;
                },
                backgroundMs,
                Easing.CubicInOut);

            var logo = _dark
                ? Task.CompletedTask
                : Task.WhenAll(
                    LogoDark.FadeToAsync(0, backgroundMs, Easing.CubicInOut),
                    LogoLight.FadeToAsync(1, backgroundMs, Easing.CubicInOut));

            await Task.WhenAll(background, logo);

            // 2) The ring fills clockwise from the lower left.
            _ = Gauge.FadeToAsync(1, 200, Easing.CubicOut);
            _ = Word.FadeToAsync(1, 300, Easing.CubicOut);
            await AnimateAsync(value => Gauge.Progress = value, fillMs, Easing.CubicInOut);

            // 3) Short flash around the ring and a small pulse of the logo when the ring is full.
            await AnimateAsync(
                value =>
                {
                    Gauge.Halo = value < 0.4 ? value / 0.4 : (1 - value) / 0.6;
                    LogoHost.Scale = 1 + 0.05 * Math.Sin(Math.PI * value);
                },
                pulseMs);
            LogoHost.Scale = 1;

            // 4) Everything fades out and the main page (same background) takes over.
            await Task.WhenAll(
                Gauge.FadeToAsync(0, exitMs, Easing.CubicIn),
                LogoHost.FadeToAsync(0, exitMs, Easing.CubicIn),
                Word.FadeToAsync(0, exitMs, Easing.CubicIn));
        }
        catch
        {
        }
    }

    /// <summary>Runs <paramref name="step"/> from 0 to 1 over <paramref name="milliseconds"/>; the task ends when the animation does.</summary>
    private Task AnimateAsync(Action<double> step, uint milliseconds, Easing? easing = null)
    {
        var done = new TaskCompletionSource<bool>();
        var animation = new Animation(step, 0, 1, easing);
        animation.Commit(
            this,
            "loading_" + Guid.NewGuid().ToString("N"),
            16,
            milliseconds,
            finished: (_, cancelled) => done.TrySetResult(!cancelled));
        return done.Task;
    }

    private static Color Mix(Color from, Color to, double t) =>
        new(
            (float)(from.Red + (to.Red - from.Red) * t),
            (float)(from.Green + (to.Green - from.Green) * t),
            (float)(from.Blue + (to.Blue - from.Blue) * t),
            1f);

    private static Color ResolveColor(string key, string fallback)
    {
        try
        {
            if (Application.Current?.Resources.TryGetValue(key, out var value) == true && value is Color colour)
                return colour;
        }
        catch
        {
        }

        return Color.FromArgb(fallback);
    }
}
