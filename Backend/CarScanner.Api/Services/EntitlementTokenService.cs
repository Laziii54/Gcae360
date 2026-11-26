using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace CarScanner.Api.Services;

/// <summary>
/// Issues short-lived, cryptographically signed PRO entitlement tokens.
///
/// A token is a JWS in compact form (<c>header.payload.signature</c>) signed
/// with ES256 (ECDSA P-256 + SHA-256). The mobile app only ever holds the
/// matching public key and verifies signatures locally, so a tampered local
/// database or preference file can no longer fake PRO: without the private key
/// nobody can mint a token the app will accept.
///
/// The private key is never logged, never returned by an endpoint and never
/// committed. It is read from configuration / environment only:
///
///   Entitlements:Signing:PrivateKeyP8   (or GCS_ENTITLEMENT_PRIVATE_KEY_P8)
///   Entitlements:Signing:KeyId          (default "k1"; supports rotation)
///   Entitlements:Signing:LifetimeDays   (default 7)
///   Entitlements:Signing:Issuer         (default "obd360-api")
///   Entitlements:Signing:Audience       (default "obd360-app")
///
/// With no private key configured the service reports
/// <see cref="IsConfigured"/> = false and issues nothing: verification then
/// fails closed on the client (PRO stays locked rather than being granted).
/// </summary>
public sealed class EntitlementTokenService
{
    public const string DefaultKeyId = "k1";
    public const string DefaultIssuer = "obd360-api";
    public const string DefaultAudience = "obd360-app";
    public const int DefaultLifetimeDays = 7;

    /// <summary>Hard floor/ceiling for the configured lifetime, in days.</summary>
    private const int MinLifetimeDays = 1;
    private const int MaxLifetimeDays = 30;

    private readonly ILogger<EntitlementTokenService> _log;
    private readonly string? _privateKeyPem;

    public EntitlementTokenService(IConfiguration configuration, ILogger<EntitlementTokenService> log)
    {
        _log = log;

        _privateKeyPem = Normalize(
            configuration["Entitlements:Signing:PrivateKeyP8"]
            ?? Environment.GetEnvironmentVariable("GCS_ENTITLEMENT_PRIVATE_KEY_P8"));

        KeyLength = _privateKeyPem?.Length;

        KeyId = Clean(configuration["Entitlements:Signing:KeyId"]
                      ?? Environment.GetEnvironmentVariable("GCS_ENTITLEMENT_KEY_ID"))
                ?? DefaultKeyId;

        Issuer = Clean(configuration["Entitlements:Signing:Issuer"]) ?? DefaultIssuer;
        Audience = Clean(configuration["Entitlements:Signing:Audience"]) ?? DefaultAudience;

        var days = int.TryParse(
            configuration["Entitlements:Signing:LifetimeDays"]
            ?? Environment.GetEnvironmentVariable("GCS_ENTITLEMENT_LIFETIME_DAYS"),
            out var parsed)
            ? parsed
            : DefaultLifetimeDays;

        LifetimeDays = Math.Clamp(days, MinLifetimeDays, MaxLifetimeDays);

        if (_privateKeyPem is null)
        {
            FailureReason = "no-key";
            _log.LogWarning(
                "Entitlement signing key is not configured (Entitlements:Signing:PrivateKeyP8 / " +
                "GCS_ENTITLEMENT_PRIVATE_KEY_P8). Entitlement tokens cannot be issued and the app " +
                "will keep PRO locked.");
            return;
        }

        // EC first — the algorithm every shipped app verifies. Some App Service
        // hosts refuse an ECDSA import with "The system cannot find the file
        // specified"; RSA is the fallback there, and the app accepts both.
        try
        {
            using var ecdsa = ECDsa.Create();
            ImportEc(ecdsa, _privateKeyPem);
            PublicKeyBase64 = Convert.ToBase64String(ecdsa.ExportSubjectPublicKeyInfo());
            Algorithm = "ES256";
            IsConfigured = true;
            FailureReason = null;
            return;
        }
        catch (Exception ecError)
        {
            try
            {
                using var rsa = RSA.Create();
                ImportRsa(rsa, _privateKeyPem);
                PublicKeyBase64 = Convert.ToBase64String(rsa.ExportSubjectPublicKeyInfo());
                Algorithm = "RS256";
                IsConfigured = true;
                FailureReason = null;
                return;
            }
            catch (Exception rsaError)
            {
                // A malformed key must not crash startup; it disables issuance and
                // is reported once, loudly, without the key material itself.
                FailureReason = "ec:" + Brief(ecError.Message) + " | rsa:" + Brief(rsaError.Message);
                _log.LogError(
                    "Entitlement signing key could not be loaded as EC ({Ec}) or RSA ({Rsa}).",
                    ecError.GetType().Name, rsaError.GetType().Name);
            }
        }
    }

    /// <summary>
    /// PEM first; if the platform's PEM reader rejects an otherwise valid
    /// PKCS#8 key, the same bytes are imported straight from DER. App Service
    /// has been seen to throw a bare CryptographicException from ImportFromPem
    /// for a key that every other .NET host loads.
    /// </summary>
    private static void ImportEc(ECDsa target, string pem)
    {
        try
        {
            target.ImportFromPem(pem);
            return;
        }
        catch (Exception pemError) when (pemError is not OutOfMemoryException)
        {
            var der = PemBody(pem);
            if (der is null)
                throw;

            target.ImportPkcs8PrivateKey(der, out _);
        }
    }

    /// <summary>The same PEM/DER fallback for an RSA key (the App Service fallback).</summary>
    private static void ImportRsa(RSA target, string pem)
    {
        try
        {
            target.ImportFromPem(pem);
            return;
        }
        catch (Exception pemError) when (pemError is not OutOfMemoryException)
        {
            var der = PemBody(pem);
            if (der is null)
                throw;

            target.ImportPkcs8PrivateKey(der, out _);
        }
    }

    /// <summary>
    /// The base64 body of a PEM block, decoded, or null when there is none.
    /// Handles normal lines, literal <c>\n</c> escapes and a key pasted on one
    /// line without any newline.
    /// </summary>
    private static byte[]? PemBody(string pem)
    {
        var text = pem.Replace("\\n", "\n").Replace("\r", "");
        text = System.Text.RegularExpressions.Regex.Replace(text, @"-----(BEGIN|END) [^-]+-----", "");

        var body = new string(text.Where(c => !char.IsWhiteSpace(c)).ToArray());
        if (body.Length == 0)
            return null;

        try
        {
            return Convert.FromBase64String(body);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>A short, non-secret reason fragment for the operator endpoint.</summary>
    private static string Brief(string? message)
    {
        var text = (message ?? string.Empty).Replace("\r", " ").Replace("\n", " ").Trim();
        return text.Length <= 80 ? text : text[..80];
    }

    /// <summary>True when a usable private key is loaded.</summary>
    public bool IsConfigured { get; }

    /// <summary>
    /// Why signing is off, as a short non-secret code ("no-key",
    /// "import-failed:FormatException"), so an operator opening
    /// /api/entitlements/key can tell a missing setting from a malformed one.
    /// </summary>
    public string? FailureReason { get; private set; }

    /// <summary>Length of the normalized PEM — enough to tell a flattened key from a real one.</summary>
    public int? KeyLength { get; private set; }

    public string KeyId { get; }
    public string Issuer { get; }
    public string Audience { get; }
    public int LifetimeDays { get; }

    /// <summary>Signing algorithm that matches the loaded key: "ES256" or "RS256".</summary>
    public string Algorithm { get; private set; } = "ES256";

    /// <summary>SPKI DER, base64 — public data, safe to expose and to embed in the app.</summary>
    public string? PublicKeyBase64 { get; }

    /// <summary>
    /// Issues one entitlement token for an owner (an OBD360 account id, or an
    /// accountless <c>anon:</c> owner). Returns null when signing is not
    /// configured — callers must then grant nothing.
    /// </summary>
    public string? Issue(
        string? subject,
        bool hasObd,
        bool hasVin,
        string? deviceId = null,
        DateTimeOffset? now = null,
        DateTimeOffset? obdUntil = null,
        DateTimeOffset? vinUntil = null)
    {
        if (!IsConfigured || string.IsNullOrWhiteSpace(subject))
            return null;

        var issuedAt = now ?? DateTimeOffset.UtcNow;
        var expiresAt = issuedAt.AddDays(LifetimeDays);

        var tier = hasObd && hasVin ? "full" : hasObd ? "obd" : hasVin ? "vin" : "none";

        var header = new Dictionary<string, object>
        {
            ["alg"] = Algorithm,
            ["typ"] = "JWT",
            ["kid"] = KeyId
        };

        var payload = new Dictionary<string, object>
        {
            ["iss"] = Issuer,
            ["aud"] = Audience,
            ["sub"] = subject.Trim(),
            ["hasObd"] = hasObd,
            ["hasVin"] = hasVin,
            ["tier"] = tier,
            ["iat"] = issuedAt.ToUnixTimeSeconds(),
            // A minute of back-dated "not before" absorbs small clock drift
            // between the App Service and the phone.
            ["nbf"] = issuedAt.AddMinutes(-1).ToUnixTimeSeconds(),
            ["exp"] = expiresAt.ToUnixTimeSeconds(),
            ["jti"] = Guid.NewGuid().ToString("N")
        };

        if (!string.IsNullOrWhiteSpace(deviceId) && deviceId.Length <= 64)
            payload["dev"] = deviceId.Trim();

        // Where each plan itself ends. "exp" above is only this token's lifetime (LifetimeDays), so the app
        // could not otherwise show the real end of the subscription. Informational: the app never grants from it.
        if (hasObd && obdUntil is { } obdEnds)
            payload["obdExp"] = obdEnds.ToUnixTimeSeconds();

        if (hasVin && vinUntil is { } vinEnds)
            payload["vinExp"] = vinEnds.ToUnixTimeSeconds();

        var signingInput = Base64Url(JsonSerializer.SerializeToUtf8Bytes(header))
                           + "."
                           + Base64Url(JsonSerializer.SerializeToUtf8Bytes(payload));

        try
        {
            var bytes = Encoding.ASCII.GetBytes(signingInput);
            byte[] signature;

            if (Algorithm == "RS256")
            {
                using var rsa = RSA.Create();
                ImportRsa(rsa, _privateKeyPem!);
                signature = rsa.SignData(bytes, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            }
            else
            {
                using var ecdsa = ECDsa.Create();
                ImportEc(ecdsa, _privateKeyPem!);
                signature = ecdsa.SignData(
                    bytes,
                    HashAlgorithmName.SHA256,
                    DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
            }

            return signingInput + "." + Base64Url(signature);
        }
        catch (Exception ex)
        {
            _log.LogError("Entitlement token signing failed: {Error}", ex.GetType().Name);
            return null;
        }
    }

    /// <summary>
    /// The PEM arrives in whatever shape the deployment channel produced: real
    /// newlines (a file or Key Vault), the literal two-character <c>\n</c>
    /// (App Service settings, JSON) or a double-escaped <c>\\n</c>. All of them
    /// must normalize to the same text, because a value that only *looks* right
    /// fails closed (PRO stays locked) with no useful explanation.
    /// </summary>
    private static string? Normalize(string? pem)
    {
        if (string.IsNullOrWhiteSpace(pem))
            return null;

        var text = pem.Replace("\r\n", "\n").Replace('\r', '\n');
        text = text.Replace("\\r\\n", "\n")
                   .Replace("\\n", "\n")
                   .Replace("\\\n", "\n"); // stray backslash left by double escaping

        return text.Trim();
    }

    private static string? Clean(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
}
