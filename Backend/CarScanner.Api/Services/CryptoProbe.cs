using System.Security.Cryptography;

namespace CarScanner.Api.Services;

/// <summary>
/// Reports which cryptographic primitives the host can actually use. App
/// Service's Windows sandbox has been seen to fail an ECDSA key import with a
/// bare "The system cannot find the file specified", so the signing endpoint
/// needs a way to say *what* the host supports instead of only "not configured".
/// </summary>
public static class CryptoProbe
{
    public static IReadOnlyDictionary<string, string> Run()
    {
        var results = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["sha256"] = Try(() => Convert.ToHexString(SHA256.HashData(new byte[] { 1, 2, 3 })).Length.ToString()),
            ["aes"] = Try(() =>
            {
                using var aes = Aes.Create();
                aes.Key = new byte[32];
                var enc = aes.EncryptEcb(new byte[16], PaddingMode.PKCS7);
                return enc.Length.ToString();
            }),
            ["rsa"] = Try(() =>
            {
                using var rsa = RSA.Create(2048);
                var sig = rsa.SignData(new byte[] { 1, 2, 3 }, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
                return rsa.VerifyData(new byte[] { 1, 2, 3 }, sig, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)
                    ? "ok"
                    : "verify-false";
            }),
            ["ecdsa"] = Try(() =>
            {
                using var ec = ECDsa.Create(ECCurve.NamedCurves.nistP256);
                var sig = ec.SignData(new byte[] { 1, 2, 3 }, HashAlgorithmName.SHA256);
                return ec.VerifyData(new byte[] { 1, 2, 3 }, sig, HashAlgorithmName.SHA256) ? "ok" : "verify-false";
            }),
            ["ecdsa-import"] = Try(() =>
            {
                using var source = ECDsa.Create(ECCurve.NamedCurves.nistP256);
                var pem = source.ExportPkcs8PrivateKeyPem();
                using var target = ECDsa.Create();
                target.ImportFromPem(pem);
                return "ok";
            }),
            ["ecdsa-params"] = Try(() =>
            {
                using var source = ECDsa.Create(ECCurve.NamedCurves.nistP256);
                var exported = source.ExportParameters(true);
                using var copy = ECDsa.Create(exported);
                var sig = copy.SignData(new byte[] { 1, 2, 3 }, HashAlgorithmName.SHA256);
                return copy.VerifyData(new byte[] { 1, 2, 3 }, sig, HashAlgorithmName.SHA256) ? "ok" : "verify-false";
            }),
            // What container the stored Apple key actually is: version, key
            // algorithm OID and curve parameter tag. OIDs and lengths only.
            ["apple-shape"] = Try(() =>
            {
                var pem = (Environment.GetEnvironmentVariable("GCS_APPLE_PRIVATE_KEY_P8") ?? string.Empty).Trim();
                if (pem.Length == 0)
                    return "not-set";

                var text = pem.Replace("\\n", "\n").Replace("\r", "");
                text = System.Text.RegularExpressions.Regex.Replace(text, @"-----(BEGIN|END) [^-]+-----", "");
                var body = new string(text.Where(c => !char.IsWhiteSpace(c)).ToArray());
                var der = Convert.FromBase64String(body);

                var reader = new System.Formats.Asn1.AsnReader(der, System.Formats.Asn1.AsnEncodingRules.DER).ReadSequence();
                var version = reader.ReadInteger();
                var algorithm = reader.ReadSequence();
                var oid = algorithm.ReadObjectIdentifier();

                var parameters = "none";
                if (algorithm.HasData)
                {
                    var tag = algorithm.PeekTag();
                    if (tag.HasSameClassAndValue(new System.Formats.Asn1.Asn1Tag(System.Formats.Asn1.TagClass.Universal, 6)))
                        parameters = "curve:" + algorithm.ReadObjectIdentifier();
                    else
                        parameters = "tag:" + (int)tag.TagValue;
                }

                return $"v={version},oid={oid},params={parameters},der={der.Length}";
            }),
            // The real Apple App Store Server API key, loaded the way the
            // verifier loads it (the .p8 is only ES256).
            ["apple-key"] = Try(() =>
            {
                var pem = (Environment.GetEnvironmentVariable("GCS_APPLE_PRIVATE_KEY_P8") ?? string.Empty)
                    .Trim();
                if (pem.Length == 0)
                    return "not-set";

                using var key = EcPem.Load(pem, out var shape);
                var sig = key.SignData(new byte[] { 1, 2, 3 }, HashAlgorithmName.SHA256);
                return key.VerifyData(new byte[] { 1, 2, 3 }, sig, HashAlgorithmName.SHA256)
                    ? "ok:" + key.KeySize + ":" + shape
                    : "verify-false:" + shape;
            })
        };

        return results;
    }

    private static string Try(Func<string> action)
    {
        try
        {
            return action();
        }
        catch (Exception ex)
        {
            return ex.GetType().Name + ":" + Short(ex.Message);
        }
    }

    private static string Short(string? message)
    {
        var text = (message ?? string.Empty).Replace("\r", " ").Replace("\n", " ").Trim();
        return text.Length <= 60 ? text : text[..60];
    }
}
