using CarScanner.Controls;
using CarScanner.Services;
using CarScanner.Services.Localization;
using Microsoft.Maui.Controls.Shapes;

namespace CarScanner.Views;

/// <summary>
/// Asks for the six-digit code that was emailed (email verification, sign-in code, password reset). It replaces the
/// system prompt dialog because that dialog cannot tell the phone "this is a one-time code": the field here is an
/// <see cref="OtpEntry"/>, so iOS and Android can offer the code above the keyboard. Built in code in the same flat
/// style as <see cref="ConsentPage"/>; colours come from the theme resources, so it follows light and dark.
/// The result is the six digits, or null when the person cancels (button or system back). Nothing is submitted
/// automatically: the confirm button works only when all six digits are there, and the person taps it.
/// </summary>
public sealed class CodeEntryPage : ContentPage
{
    private readonly TaskCompletionSource<string?> _result = new();
    private readonly OtpEntry _entry;
    private readonly Button _confirm;
    private bool _closing;

    private CodeEntryPage(string title, string message, string accept, string cancel)
    {
        BackgroundColor = Color.FromArgb("#99000000");
        NavigationPage.SetHasNavigationBar(this, false);
        Shell.SetNavBarIsVisible(this, false);

        var titleLabel = new Label
        {
            Text = title,
            FontSize = 20,
            FontAttributes = FontAttributes.Bold,
            LineBreakMode = LineBreakMode.WordWrap
        };
        titleLabel.SetDynamicResource(Label.TextColorProperty, "TextColor");
        SemanticProperties.SetHeadingLevel(titleLabel, SemanticHeadingLevel.Level1);

        var body = new Label
        {
            Text = message,
            FontSize = 13.5,
            LineBreakMode = LineBreakMode.WordWrap,
            LineHeight = 1.15
        };
        body.SetDynamicResource(Label.TextColorProperty, "SubTextColor");

        _entry = new OtpEntry
        {
            Keyboard = Keyboard.Numeric,
            Placeholder = "123456",
            FontSize = 28,
            FontFamily = "OpenSansSemibold",
            CharacterSpacing = 8,
            HorizontalTextAlignment = TextAlignment.Center,
            BackgroundColor = Colors.Transparent,
            ReturnType = ReturnType.Done,
            ClearButtonVisibility = ClearButtonVisibility.Never
        };
        _entry.SetDynamicResource(Entry.TextColorProperty, "TextColor");
        _entry.SetDynamicResource(Entry.PlaceholderColorProperty, "BorderColor");
        SemanticProperties.SetDescription(_entry, LocalizationService.T(title));
        _entry.TextChanged += OnTextChanged;
        _entry.Completed += (_, _) => TryConfirm();

        var field = new Border
        {
            StrokeThickness = 1.2,
            StrokeShape = new RoundRectangle { CornerRadius = 12 },
            Padding = new Thickness(8, 2),
            Content = _entry
        };
        field.SetDynamicResource(VisualElement.BackgroundColorProperty, "PageBg");
        field.Stroke = Application.Current?.Resources.TryGetValue("BorderColor", out var fieldBorder) == true && fieldBorder is Color fieldColor
            ? new SolidColorBrush(fieldColor)
            : new SolidColorBrush(Colors.Gray);

        _confirm = new Button
        {
            Text = accept,
            HeightRequest = 48,
            CornerRadius = 12,
            FontAttributes = FontAttributes.Bold,
            TextColor = Colors.White,
            IsEnabled = false,
            Opacity = 0.5
        };
        _confirm.SetDynamicResource(VisualElement.BackgroundColorProperty, "Primary");
        _confirm.Clicked += (_, _) => TryConfirm();
        AutomationProperties.SetName(_confirm, LocalizationService.T(accept));

        var cancelButton = new Button
        {
            Text = cancel,
            HeightRequest = 48,
            CornerRadius = 12,
            BackgroundColor = Colors.Transparent,
            BorderWidth = 1.2
        };
        cancelButton.SetDynamicResource(Button.TextColorProperty, "TextColor");
        cancelButton.SetDynamicResource(Button.BorderColorProperty, "BorderColor");
        cancelButton.Clicked += (_, _) => Close(null);
        AutomationProperties.SetName(cancelButton, LocalizationService.T(cancel));

        // A long text (small phone, big font, translated) scrolls; the field and the buttons stay visible below.
        var card = new Border
        {
            StrokeThickness = 1,
            StrokeShape = new RoundRectangle { CornerRadius = 20 },
            Padding = new Thickness(20, 20, 20, 16),
            MaximumWidthRequest = 440,
            HorizontalOptions = LayoutOptions.Fill,
            VerticalOptions = LayoutOptions.Center,
            Margin = new Thickness(18, 24),
            Content = new Grid
            {
                RowSpacing = 12,
                RowDefinitions =
                {
                    new RowDefinition(GridLength.Auto),
                    new RowDefinition(GridLength.Star),
                    new RowDefinition(GridLength.Auto),
                    new RowDefinition(GridLength.Auto)
                },
                Children =
                {
                    titleLabel,
                    new ScrollView { Content = body }.Row(1),
                    field.Row(2),
                    new VerticalStackLayout { Spacing = 8, Children = { _confirm, cancelButton } }.Row(3)
                }
            }
        };
        card.SetDynamicResource(VisualElement.BackgroundColorProperty, "CardBg");
        card.Stroke = Application.Current?.Resources.TryGetValue("BorderColor", out var border) == true && border is Color borderColor
            ? new SolidColorBrush(borderColor)
            : new SolidColorBrush(Colors.Gray);

        // Keep the card inside the screen: about 85 % of the height at most.
        var heightDp = DeviceDisplay.Current.MainDisplayInfo.Height / Math.Max(1, DeviceDisplay.Current.MainDisplayInfo.Density);
        if (heightDp > 0)
            card.MaximumHeightRequest = heightDp * 0.85;

        Content = card;
    }

    private void OnTextChanged(object? sender, TextChangedEventArgs e)
    {
        var typed = e.NewTextValue ?? string.Empty;
        var digits = OtpCodeText.Digits(typed);

        // The field keeps digits only (a pasted "123 456" or an autofilled code with a separator becomes 123456).
        // Writing the cleaned text back raises this event again, which then updates the button.
        if (!string.Equals(digits, typed, StringComparison.Ordinal))
        {
            _entry.Text = digits;
            return;
        }

        var complete = OtpCodeText.IsComplete(digits);
        _confirm.IsEnabled = complete;
        _confirm.Opacity = complete ? 1 : 0.5;
    }

    private void TryConfirm()
    {
        var digits = OtpCodeText.Digits(_entry.Text);
        if (OtpCodeText.IsComplete(digits))
            Close(digits);
    }

    private void Close(string? code)
    {
        if (_closing)
            return;

        _closing = true;
        _result.TrySetResult(code);
        MainThread.BeginInvokeOnMainThread(async () =>
        {
            try { await Navigation.PopModalAsync(false); }
            catch { /* already gone */ }
        });
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();

        // Open the keyboard once the page is on screen: the system offers the emailed code above it, and only for a
        // field that has focus.
        Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(300), () =>
        {
            if (!_closing)
                _entry.Focus();
        });
    }

    protected override bool OnBackButtonPressed()
    {
        Close(null);
        return true;
    }

    /// <summary>
    /// Shows the code page and returns the six digits, or null when the person cancelled or the page could not be
    /// shown (callers already treat null as "no code entered").
    /// </summary>
    public static async Task<string?> ShowAsync(string title, string message, string accept, string cancel)
    {
        var navigation = Shell.Current?.Navigation ?? Application.Current?.Windows.FirstOrDefault()?.Page?.Navigation;
        if (navigation is null)
            return null;

        var page = new CodeEntryPage(title, message, accept, cancel);
        await navigation.PushModalAsync(page, false);
        return await page._result.Task;
    }
}
