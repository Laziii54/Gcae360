using CarScanner.Controls;
using CarScanner.Services.OBD;
using Microsoft.Maui.Controls.Shapes;

namespace CarScanner.Views;

/// <summary>
/// One-time notice shown right after the app has connected to an OBD2 adapter and returned to Home: a cheap or
/// weak adapter reads less information from the car. Georgian or English (other languages see English, like the
/// rest of the code-built pages). Built in code, no XAML, in the same flat style as <see cref="LanguagePickerPage"/>.
/// </summary>
public sealed class AdapterQualityNoticePage : ContentPage
{
    /// <summary>Preference that remembers the notice was shown. Never reset by the app.</summary>
    private const string ShownKey = "adapter_quality_notice_shown";

    private bool _closing;

    private AdapterQualityNoticePage()
    {
        var dark = Application.Current?.RequestedTheme == AppTheme.Dark;

        var cardBg = Res("CardBg", dark ? Color.FromArgb("#1E293B") : Colors.White);
        var text = Res("TextColor", dark ? Colors.White : Color.FromArgb("#111827"));
        var subText = Res("SubTextColor", dark ? Color.FromArgb("#94A3B8") : Color.FromArgb("#5D636B"));
        var border = Res("BorderColor", dark ? Color.FromArgb("#334155") : Color.FromArgb("#DCDFE3"));
        var accent = Res("Primary", Color.FromArgb("#2563EB"));

        BackgroundColor = Color.FromArgb("#99000000");
        NavigationPage.SetHasNavigationBar(this, false);
        Shell.SetNavBarIsVisible(this, false);

        var title = new Label
        {
            Text = ObdLang.L(
                "ადაპტერის ხარისხი გავლენას ახდენს შედეგზე",
                "Adapter quality affects the result"),
            TextColor = text,
            FontSize = 20,
            FontAttributes = FontAttributes.Bold,
            HorizontalTextAlignment = TextAlignment.Center
        };
        SemanticProperties.SetHeadingLevel(title, SemanticHeadingLevel.Level1);

        var intro = new Label
        {
            Text = ObdLang.L(
                "იაფი ან სუსტი OBD2 ადაპტერი მანქანიდან ნაკლებ ინფორმაციას წამოიღებს: ზოგი სისტემა ან გრძელი პასუხი შეიძლება საერთოდ ვერ წაიკითხოს.",
                "A cheap or weak OBD2 adapter will read less information from the car: some systems or long responses may not be read at all."),
            TextColor = subText,
            FontSize = 15,
            HorizontalTextAlignment = TextAlignment.Center
        };

        var benefit = new Label
        {
            Text = ObdLang.L(
                "ხარისხიანი ადაპტერით წაკითხვა უფრო სრული და სტაბილურია.",
                "With a quality adapter the reading is more complete and stable."),
            TextColor = subText,
            FontSize = 15,
            HorizontalTextAlignment = TextAlignment.Center
        };

        var button = new Button
        {
            Text = ObdLang.L("გასაგებია", "Got it"),
            BackgroundColor = accent,
            TextColor = Colors.White,
            FontSize = 17,
            FontAttributes = FontAttributes.Bold,
            CornerRadius = 14,
            HeightRequest = 52,
            Margin = new Thickness(0, 12, 0, 0)
        };
        button.Clicked += async (_, _) => await CloseAsync();

        var once = new Label
        {
            Text = ObdLang.L(
                "ეს შეტყობინება მხოლოდ ერთხელ გამოჩნდება",
                "This message is shown only once"),
            TextColor = subText,
            FontSize = 13,
            HorizontalTextAlignment = TextAlignment.Center
        };

        var content = new VerticalStackLayout
        {
            Spacing = 10,
            Children = { new AdapterWarningView(), title, intro, benefit, button, once }
        };

        var maxHeight = Math.Max(
            320,
            DeviceDisplay.Current.MainDisplayInfo.Height / DeviceDisplay.Current.MainDisplayInfo.Density * 0.86);

        var card = new Border
        {
            BackgroundColor = cardBg,
            Stroke = border,
            StrokeThickness = 1,
            StrokeShape = new RoundRectangle { CornerRadius = 26 },
            Padding = new Thickness(24, 24, 24, 20),
            Margin = new Thickness(20),
            MaximumWidthRequest = 420,
            VerticalOptions = LayoutOptions.Center,
            HorizontalOptions = LayoutOptions.Fill,
            Content = new ScrollView { MaximumHeightRequest = maxHeight, Content = content }
        };

        Content = new Grid { Children = { card } };
    }

    /// <summary>
    /// Shows the notice if it has never been shown. Returns as soon as it is on screen (it does not wait for the
    /// user), so it can be called from the connection flow without holding it up. It is skipped, and tried again
    /// after the next connection, when another modal (for example the consent question) is already open.
    /// Never throws: a courtesy notice must not break connecting.
    /// </summary>
    public static async Task ShowOnceAsync()
    {
        try
        {
            if (Preferences.Default.Get(ShownKey, false))
                return;

            var navigation = Shell.Current?.Navigation ?? Application.Current?.Windows.FirstOrDefault()?.Page?.Navigation;
            if (navigation is null || navigation.ModalStack.Count > 0)
                return;

            await navigation.PushModalAsync(new AdapterQualityNoticePage(), false);

            // Remembered only once it is really on screen, so a failed attempt is tried again next time.
            Preferences.Default.Set(ShownKey, true);
        }
        catch (Exception ex)
        {
            CarScanner.Services.CommandErrors.Report(ex, "AdapterQualityNoticePage.ShowOnceAsync");
        }
    }

    private async Task CloseAsync()
    {
        if (_closing)
            return;

        _closing = true;

        try
        {
            await Navigation.PopModalAsync(false);
        }
        catch
        {
            // Already dismissed.
        }
    }

    protected override bool OnBackButtonPressed()
    {
        _ = CloseAsync();
        return true;
    }

    private static Color Res(string key, Color fallback)
    {
        if (Application.Current?.Resources.TryGetValue(key, out var value) == true && value is Color color)
            return color;

        return fallback;
    }
}
