namespace CarScanner.Services.Entitlements;

/// <summary>
/// The PUBLIC keys the app trusts for PRO entitlement tokens.
///
/// Only public keys belong here — never the private signing key, which lives
/// exclusively on the backend (Azure App Service setting
/// <c>Entitlements__Signing__PrivateKeyP8</c>, ideally sourced from Key Vault).
///
/// Each entry is <c>kid → base64(SPKI DER)</c> and matches the backend's
/// <c>Entitlements:Signing:KeyId</c>. Keeping more than one entry is what makes
/// key rotation possible: publish the new key pair, have the backend start
/// issuing under the new <c>kid</c>, and keep the old public key here until every
/// token signed with it has expired (at most <c>LifetimeDays</c>, default 7).
///
/// To rotate:
///   1. generate an ECDSA P-256 key pair;
///   2. put the private key in App Service as <c>Entitlements__Signing__PrivateKeyP8</c>
///      and set <c>Entitlements__Signing__KeyId</c> to the new id;
///   3. add the new public key below (keep the old one);
///   4. after one token lifetime, delete the old entry and rebuild.
/// </summary>
public static class EntitlementTokenKeys
{
    /// <summary>kid of the current signing key (production <c>k3</c>, RSA).</summary>
    public const string CurrentKeyId = "k3";

    private static readonly Dictionary<string, string> Keys = new(StringComparer.Ordinal)
    {
        // k1 — the original production key. Its private half was never installed
        // on the backend, so no token was ever signed with it; it stays trusted
        // only until the (at most 7-day) token lifetime has passed.
        ["k1"] =
            "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEEGebbZrDOdWTyQyFVlmdhYhyGtBz" +
            "ECBy6oiIRL5MvLEXibkgG8pneVHxhBp7Hw7PSETPzDvHMfizY/T3ou4UKA==",

        // k2 — EC P-256. Kept because a token signed with it (from a host whose
        // CNG provider does import EC keys) is still valid if one was ever issued.
        ["k2"] =
            "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAER62zci918w5rXnHXrxBYywQFqNt2" +
            "NcQ6NJqsG40dHw67aJDXPMt5mp/dtro9astIemz0ujR15T63wq1BYUTA/w==",

        // k3 — RSA-2048, the key the backend actually signs with: the App
        // Service host used in production refuses to import EC private keys
        // ("The system cannot find the file specified") although it can create
        // and use them. RS256 is the algorithm paired with this key.
        // Its private half exists only as Entitlements__Signing__PrivateKeyP8
        // with Entitlements__Signing__KeyId=k3; the public half below must stay
        // equal to what GET /api/entitlements/key reports.
        [CurrentKeyId] =
            "MIIBIjANBgkqhkiG9w0BAQEFAAOCAQ8AMIIBCgKCAQEAtUlEkuFZOWPEoX0dV8yZYxHgf2xuUeWQOmHLRx/kiCnMDgjh/AFqrpmeXNa44OiPmuoPhfd2qqFSYDWEObqsD+SNqZalKQLWCffu5g4ytECflmTJD5Y0y7mEmAUrTcwPQS7zNZkPlyRFeQGJV36k1LzbPmhA+CMxSJsz11Pr8+12SS/hvjltaOgYyox/8bFkcR/glDWLpexg/m90Ju+5sCyvBLrMZUFDhvK9rgFfRHQ3yHLN4CItdGwemRZZLicwS/LbYATIr0sEl8KhPlu35eZKbFjpm77zxEMi1V9tvoslHfk7c7eIIx6G1s6xpBmSyU8ILKU4xbnKrv+K0R1GhQIDAQAB"
    };

    /// <summary>The trusted key set, keyed by <c>kid</c>.</summary>
    public static IReadOnlyDictionary<string, string> Trusted => Keys;
}
