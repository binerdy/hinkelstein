using System.Text;
using Hinkelstein.Core.Shell.Signing;
using Org.BouncyCastle.Asn1;
using Org.BouncyCastle.Asn1.X509;
using Org.BouncyCastle.Crypto.Digests;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.X509;

namespace Hinkelstein.Pkcs11.Objects;

// Shows every key as the three objects programs look for: certificate, public key and private key. The same id ties them together.
internal static class ObjectCatalog
{
    private const uint Certificate = 1;
    private const uint PublicKey = 2;
    private const uint PrivateKey = 3;
    private const uint Rsa = 0x00;
    private const uint Curve = 0x03;
    private const uint Edwards = 0x40;
    private const int IdLength = 20;

    public static IEnumerable<TokenObject> Describe(OfferedKey offer)
    {
        var key = new SigningKey(offer);

        // The entry counts too: Java shows only one of two keys with the same id.
        var id = Identify([.. Encoding.UTF8.GetBytes(offer.Id), .. offer.PublicKey.Span]);
        var certificates = offer.Certificates.Select(certificate => new X509Certificate(certificate.ToArray())).ToList();
        yield return Describe(certificates[0], offer.Title).With(AttributeType.Id, id);
        foreach (var issuer in certificates.Skip(1))
        {
            yield return Describe(issuer, issuer.SubjectDN.ToString())
                .With(AttributeType.Id, Identify(SubjectPublicKeyInfoFactory.CreateSubjectPublicKeyInfo(issuer.GetPublicKey()).GetDerEncoded()));
        }

        var subject = certificates[0].SubjectDN.GetDerEncoded();
        yield return DescribeKey(new TokenObject(), key, PublicKey, offer.Title, id, subject)
            .With(AttributeType.Private, value: false)
            .With(AttributeType.Verify, value: true)
            .With(AttributeType.VerifyRecover, value: false)
            .With(AttributeType.Encrypt, value: false)
            .With(AttributeType.Wrap, value: false);
        yield return DescribeKey(new TokenObject { Key = key }, key, PrivateKey, offer.Title, id, subject)
            .With(AttributeType.Private, value: true)
            .With(AttributeType.Sign, value: true)
            .With(AttributeType.SignRecover, value: false)
            .With(AttributeType.Decrypt, value: false)
            .With(AttributeType.Unwrap, value: false)
            .With(AttributeType.Sensitive, value: true)
            .With(AttributeType.AlwaysSensitive, value: false)
            .With(AttributeType.Extractable, value: false)
            .With(AttributeType.NeverExtractable, value: false)
            .With(AttributeType.AlwaysAuthenticate, value: false);
    }

    private static TokenObject Describe(X509Certificate certificate, string label) => new TokenObject()
        .With(AttributeType.Class, Certificate)
        .With(AttributeType.Token, value: true)
        .With(AttributeType.Private, value: false)
        .With(AttributeType.Modifiable, value: false)
        .With(AttributeType.Label, label)
        .With(AttributeType.CertificateType, 0)
        .With(AttributeType.CertificateCategory, 0)
        .With(AttributeType.Trusted, value: false)
        .With(AttributeType.Subject, certificate.SubjectDN.GetDerEncoded())
        .With(AttributeType.Issuer, certificate.IssuerDN.GetDerEncoded())
        .With(AttributeType.SerialNumber, new DerInteger(certificate.SerialNumber).GetDerEncoded())
        .With(AttributeType.Value, certificate.GetEncoded());

    private static TokenObject DescribeKey(TokenObject target, SigningKey key, uint kind, string label, byte[] id, byte[] subject)
    {
        target
            .With(AttributeType.Class, kind)
            .With(AttributeType.Token, value: true)
            .With(AttributeType.Modifiable, value: false)
            .With(AttributeType.Local, value: false)
            .With(AttributeType.Derive, value: false)
            .With(AttributeType.Label, label)
            .With(AttributeType.Id, id)
            .With(AttributeType.Subject, subject);
        var info = SubjectPublicKeyInfoFactory.CreateSubjectPublicKeyInfo(key.PublicKey);
        if (key.PublicKey is RsaKeyParameters rsa)
        {
            return target
                .With(AttributeType.KeyType, Rsa)
                .With(AttributeType.Modulus, rsa.Modulus.ToByteArrayUnsigned())
                .With(AttributeType.ModulusBits, (uint)rsa.Modulus.BitLength)
                .With(AttributeType.PublicExponent, rsa.Exponent.ToByteArrayUnsigned());
        }

        return target
            .With(AttributeType.KeyType, key.PublicKey is ECPublicKeyParameters ? Curve : Edwards)
            .With(AttributeType.CurveParameters, ParametersOf(info))
            .With(AttributeType.CurvePoint, new DerOctetString(info.PublicKey.GetBytes()).GetDerEncoded());
    }

    // Edwards curves are named by the algorithm itself, the others by its parameter.
    private static byte[] ParametersOf(SubjectPublicKeyInfo info) =>
        (info.Algorithm.Parameters?.ToAsn1Object() ?? info.Algorithm.Algorithm).GetDerEncoded();

    private static byte[] Identify(ReadOnlySpan<byte> origin)
    {
        var digest = new Sha256Digest();
        var hash = new byte[digest.GetDigestSize()];
        digest.BlockUpdate(origin);
        digest.DoFinal(hash);
        return hash[..IdLength];
    }
}
