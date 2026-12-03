using CarScanner.Services;
using Xunit;

namespace CarScanner.Tests;

/// <summary>
/// The emailed code is asked for on a page whose field is marked as a one-time code (iOS and Android autofill).
/// The text rules are pure and run here; the platform hints and the wiring are source-level checks only, which say
/// nothing about what a real phone offers above its keyboard.
/// </summary>
public sealed class OtpCodeTextTests
{
    [Theory]
    [InlineData("123456", "123456")]
    [InlineData("123 456", "123456")]
    [InlineData("123-456", "123456")]
    [InlineData(" 9 8 7 6 5 4 ", "987654")]
    [InlineData("12ab34", "1234")]
    [InlineData("1234567", "123456")]
    [InlineData("", "")]
    [InlineData(null, "")]
    [InlineData("abc", "")]
    public void Digits_keeps_the_first_six_ascii_digits(string? typed, string expected) =>
        Assert.Equal(expected, OtpCodeText.Digits(typed));

    [Fact]
    public void Digits_ignores_digits_of_other_scripts()
    {
        // Arabic-Indic digits are digits for char.IsDigit but the server only accepts 0-9.
        Assert.Equal(string.Empty, OtpCodeText.Digits("١٢٣٤٥٦"));
    }

    [Theory]
    [InlineData("123456", true)]
    [InlineData("000000", true)]
    [InlineData("12345", false)]
    [InlineData("1234567", false)]
    [InlineData("12345a", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsComplete_needs_exactly_six_digits(string? text, bool expected) =>
        Assert.Equal(expected, OtpCodeText.IsComplete(text));

    private static string Root
    {
        get
        {
            var dir = AppContext.BaseDirectory;
            for (var i = 0; i < 12; i++)
            {
                if (File.Exists(Path.Combine(dir, "CarScanner.csproj")))
                    return dir;
                dir = Path.GetDirectoryName(dir) ?? dir;
            }

            throw new DirectoryNotFoundException("repository root not found");
        }
    }

    private static string Read(params string[] parts) => File.ReadAllText(Path.Combine(new[] { Root }.Concat(parts).ToArray()));

    [Fact]
    public void The_field_carries_the_platform_one_time_code_hints()
    {
        var source = Read("Controls", "OtpEntry.cs");

        Assert.Contains("UITextContentType.OneTimeCode", source);
        Assert.Contains("emailOTPCode", source);
        Assert.Contains("SetAutofillHints", source);
        Assert.Contains("ImportantForAutofill.Yes", source);
    }

    [Fact]
    public void The_hints_are_registered_when_the_app_is_built()
    {
        Assert.Contains("OtpEntry.RegisterPlatformHints()", Read("MauiProgram.cs"));
    }

    [Fact]
    public void The_code_page_uses_the_code_field_and_a_six_digit_rule()
    {
        var source = Read("Views", "CodeEntryPage.cs");

        Assert.Contains("new OtpEntry", source);
        Assert.Contains("OtpCodeText.IsComplete", source);
        Assert.Contains("Keyboard.Numeric", source);
    }

    [Fact]
    public void Verification_and_sign_in_codes_are_asked_for_on_the_code_page_not_in_a_system_prompt()
    {
        var verification = Read("Services", "EmailVerificationFlow.cs");
        Assert.Contains("CodeEntryPage.ShowAsync", verification);
        Assert.DoesNotContain("DisplayPromptLocalizedAsync", verification);

        // Sign-in code, account-linking code and password-reset code are all on the account page.
        var account = Read("Views", "AccountPage.xaml.cs");
        Assert.Equal(3, System.Text.RegularExpressions.Regex.Matches(account, "CodeEntryPage\\.ShowAsync").Count);
        Assert.DoesNotContain("placeholder: \"123456\"", account);
    }
}
