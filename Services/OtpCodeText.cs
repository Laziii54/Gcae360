namespace CarScanner.Services;

/// <summary>
/// The text rules of the one-time code field. Every code the server emails (email verification, sign-in code,
/// password reset) is exactly six digits, so the field keeps digits only and the confirm button waits for all six.
/// Pure on purpose (no MAUI types), so it is covered by the unit tests.
/// </summary>
public static class OtpCodeText
{
    public const int Length = 6;

    /// <summary>The ASCII digits of <paramref name="text"/>, at most <see cref="Length"/> of them. Spaces, dashes and
    /// other characters (a code pasted as "123 456" or "123-456") are dropped.</summary>
    public static string Digits(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return string.Empty;

        var buffer = new char[Math.Min(text.Length, Length)];
        var count = 0;
        foreach (var c in text)
        {
            if (c is < '0' or > '9')
                continue;

            buffer[count++] = c;
            if (count == Length)
                break;
        }

        return new string(buffer, 0, count);
    }

    /// <summary>True when <paramref name="text"/> is exactly a full six-digit code.</summary>
    public static bool IsComplete(string? text) => text is { Length: Length } && Digits(text).Length == Length;
}
