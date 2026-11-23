using System.Formats.Asn1;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace CarScanner.Api.Services;

/// <summary>
/// Loads an EC private key from a PEM without relying on
/// <see cref="ECDsa.ImportFromPem"/>.
///
/// The App Service host used in production answers that call with
/// "The system cannot find the file specified" for every EC key, while creating
/// a key from explicit <see cref="ECParameters"/> works. Apple's App Store
/// Server API only signs with ES256 (the .p8 key), so this path is what keeps
/// iOS purchase verification alive on that host.
///
/// Both containers are accepted: PKCS#8 ("BEGIN PRIVATE KEY", Apple's .p8) and
/// SEC1 ("BEGIN EC PRIVATE KEY", what OpenSSL writes by default). A value
/// pasted into an App Service text field may also arrive with the newlines
/// lost, so the PEM body is rebuilt by whitespace removal.
/// </summary>
public static class EcPem
{
    private const string EcPublicKeyOid = "1.2.840.10045.2.1";
    private const string Prime256v1Oid = "1.2.840.10045.3.1.7";
    private const string Secp384r1Oid = "1.3.132.0.34";
    private const string Secp521r1Oid = "1.3.132.0.35";

    /// <summary>The normal PEM import first, then the parameter-built key.</summary>
    public static ECDsa Load(string pem) => Load(pem, out _);

    /// <summary>As <see cref="Load(string)"/>, also reporting how the key was read.</summary>
    public static ECDsa Load(string pem, out string shape)
    {
        try
        {
            var direct = ECDsa.Create();
            try
            {
                direct.ImportFromPem(pem);
                shape = "pem";
                return direct;
            }
            catch
            {
                direct.Dispose();
            }
        }
        catch
        {
            // Fall through to the parameter path.
        }

        return LoadParametersOnly(pem, out shape);
    }

    /// <summary>
    /// Skips <see cref="ECDsa.ImportFromPem"/> entirely — the path that fails on
    /// the production host. Exposed so the fallback is covered by a test even on
    /// a machine where the normal import works.
    /// </summary>
    public static ECDsa LoadParametersOnly(string pem, out string shape)
    {
        var der = PemBody(pem) ?? throw new CryptographicException("No PEM body in the value.");

        try
        {
            var key = FromPkcs8(der);
            shape = "pkcs8";
            return key;
        }
        catch (Exception pkcs8Error)
        {
            try
            {
                var key = FromSec1(der);
                shape = "sec1";
                return key;
            }
            catch (Exception sec1Error)
            {
                throw new CryptographicException(
                    "pkcs8: " + pkcs8Error.Message + " | sec1: " + sec1Error.Message);
            }
        }
    }

    /// <summary>True when the key can be loaded by any path.</summary>
    public static bool CanLoad(string? pem)
    {
        if (string.IsNullOrWhiteSpace(pem))
            return false;

        try
        {
            using var key = Load(pem);
            return key.KeySize >= 256;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>PKCS#8: SEQUENCE { INTEGER, SEQUENCE { OID, OID }, OCTET STRING }.</summary>
    private static ECDsa FromPkcs8(byte[] der)
    {
        var info = new AsnReader(der, AsnEncodingRules.BER).ReadSequence();
        info.ReadInteger(); // version
        var algorithm = info.ReadSequence();
        if (algorithm.ReadObjectIdentifier() != EcPublicKeyOid)
            throw new CryptographicException("Not an EC private key.");

        var curveOid = algorithm.ReadObjectIdentifier();
        var inner = info.ReadOctetString();

        var ec = new AsnReader(inner, AsnEncodingRules.BER).ReadSequence();
        ec.ReadInteger(); // ECPrivateKey version (1)
        var d = ec.ReadOctetString();
        return Build(curveOid, d, ReadPublicPoint(ec));
    }

    /// <summary>SEC1: SEQUENCE { INTEGER, OCTET STRING, [0] curve OID?, [1] public point? }.</summary>
    private static ECDsa FromSec1(byte[] der)
    {
        var seq = new AsnReader(der, AsnEncodingRules.BER).ReadSequence();
        seq.ReadInteger(); // version (1)
        var d = seq.ReadOctetString();

        string? curveOid = null;
        byte[]? point = null;

        while (seq.HasData)
        {
            var tag = seq.PeekTag();
            if (tag.TagClass != TagClass.ContextSpecific)
            {
                seq.ReadEncodedValue();
                continue;
            }

            if (tag.TagValue == 0)
            {
                var parameters = seq.ReadSequence(new Asn1Tag(TagClass.ContextSpecific, 0));
                curveOid = parameters.ReadObjectIdentifier();
            }
            else if (tag.TagValue == 1)
            {
                point = seq.ReadBitString(out _, new Asn1Tag(TagClass.ContextSpecific, 1));
            }
            else
            {
                seq.ReadEncodedValue();
            }
        }

        return Build(curveOid ?? Prime256v1Oid, d, point);
    }

    /// <summary>[1] IMPLICIT BIT STRING holding the uncompressed point (0x04 || X || Y).</summary>
    private static byte[]? ReadPublicPoint(AsnReader reader)
    {
        while (reader.HasData)
        {
            var tag = reader.PeekTag();
            if (tag.HasSameClassAndValue(new Asn1Tag(TagClass.ContextSpecific, 1)))
                return reader.ReadBitString(out _, new Asn1Tag(TagClass.ContextSpecific, 1));

            reader.ReadEncodedValue();
        }

        return null;
    }

    private static ECDsa Build(string curveOid, byte[] d, byte[]? point)
    {
        if (point is not { Length: 65 } p || p[0] != 0x04)
            throw new CryptographicException("The key has no usable public point.");

        var parameters = new ECParameters
        {
            Curve = curveOid switch
            {
                Prime256v1Oid => ECCurve.NamedCurves.nistP256,
                Secp384r1Oid => ECCurve.NamedCurves.nistP384,
                Secp521r1Oid => ECCurve.NamedCurves.nistP521,
                _ => throw new CryptographicException("Unsupported EC curve " + curveOid)
            },
            D = d,
            Q = new ECPoint { X = p[1..33], Y = p[33..65] }
        };

        return ECDsa.Create(parameters);
    }

    /// <summary>
    /// The base64 body of a PEM, whatever shape it was pasted in: normal lines,
    /// literal <c>\n</c> escapes, or the whole key on one line (newlines lost).
    /// A missing body returns null, so the caller reports a real reason instead
    /// of an ASN.1 parse error.
    /// </summary>
    private static byte[]? PemBody(string pem)
    {
        var text = pem.Replace("\\n", "\n").Replace("\r", "");
        text = Regex.Replace(text, @"-----(BEGIN|END) [^-]+-----", "");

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
}
