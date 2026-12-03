namespace CarScanner.Controls;

/// <summary>
/// The field for a code that arrives by email. It is a plain <see cref="Entry"/>; the only difference is the
/// platform hint set by <see cref="RegisterPlatformHints"/>, which tells the phone "this is a one-time code" so the
/// system can offer the code above the keyboard instead of the user switching apps to copy it.
/// <list type="bullet">
/// <item>iOS: <c>UITextContentType.OneTimeCode</c>. iOS suggests codes from SMS and, on iOS 17 and later, from
/// emails that arrive in the Apple Mail app.</item>
/// <item>Android: the autofill hints <c>emailOTPCode</c> and <c>smsOTPCode</c> (Android 8 and later). Whether a
/// suggestion for an emailed code appears depends on the autofill service the phone uses.</item>
/// </list>
/// The system dialog behind <c>DisplayPromptAsync</c> cannot carry these hints, which is why the code is asked for
/// on <see cref="Views.CodeEntryPage"/> instead.
/// </summary>
public sealed class OtpEntry : Entry
{
    private static bool _registered;

    /// <summary>Adds the hints to every <see cref="OtpEntry"/> handler. Call once while the app is being built.</summary>
    public static void RegisterPlatformHints()
    {
        if (_registered)
            return;
        _registered = true;

        // Entry's static constructor remaps some handler mappings the first time Entry is used; run it first so the
        // mapping appended below lands on top of the final set (the same precaution as the label translation hook).
        System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(typeof(Entry).TypeHandle);

#if ANDROID
        Microsoft.Maui.Handlers.EntryHandler.Mapper.AppendToMapping(nameof(OtpEntry), (handler, view) =>
        {
            if (view is not OtpEntry || handler.PlatformView is not Android.Widget.EditText editText)
                return;

            if (OperatingSystem.IsAndroidVersionAtLeast(26))
            {
                // "emailOTPCode" and "smsOTPCode" are the platform hint names (androidx HintConstants); plain strings
                // are used because the View.AutofillHint* constants only exist from a later API level.
                editText.SetAutofillHints("emailOTPCode", "smsOTPCode");
                editText.ImportantForAutofill = Android.Views.ImportantForAutofill.Yes;
            }
        });
#elif IOS
        Microsoft.Maui.Handlers.EntryHandler.Mapper.AppendToMapping(nameof(OtpEntry), (handler, view) =>
        {
            if (view is OtpEntry && handler.PlatformView is UIKit.UITextField textField)
                textField.TextContentType = UIKit.UITextContentType.OneTimeCode;
        });
#endif
    }
}
