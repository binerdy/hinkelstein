using System.Security.Cryptography;
using System.Text;
using Org.BouncyCastle.Asn1.X509;
using Org.BouncyCastle.Crypto.Operators;
using Org.BouncyCastle.Security;
using Org.BouncyCastle.Security.Certificates;
using Org.BouncyCastle.X509;

namespace Hinkelstein.Core.Foundation.Cryptography;

// The certificate of a key, followed by those that vouch for it.
internal sealed class CertificateChain(IReadOnlyList<X509Certificate> certificates)
{
    public DateTimeOffset ExpiresAt => new(certificates[0].NotAfter);

    public string Thumbprint => Convert.ToHexStringLower(SHA256.HashData(certificates[0].GetEncoded()));

    // Windows finds certificates by this one. It only names them and protects nothing.
#pragma warning disable CA5350, RS0030, S4790
    public string Sha1Thumbprint => Convert.ToHexString(SHA1.HashData(certificates[0].GetEncoded()));
#pragma warning restore CA5350, RS0030, S4790

    public static CertificateChain Read(string text)
    {
        try
        {
            var encoded = text.Contains("-----BEGIN", StringComparison.Ordinal) ? Encoding.ASCII.GetBytes(text) : Convert.FromBase64String(text);
            var certificates = new X509CertificateParser().ReadCertificates(encoded);
            return certificates.Count > 0 ? new CertificateChain([.. certificates]) : throw new CryptographicException("There is no certificate in this text.");
        }
        catch (Exception exception) when (exception is CertificateException or IOException or ArgumentException or FormatException or InvalidCastException)
        {
            throw new CryptographicException("The certificate cannot be read.", exception);
        }
    }

    // Signed by the key itself: enough where others only check that the signer stays the same, such as Android.
    public static CertificateChain CreateSelfSigned(PrivateKey key, string name, DateTimeOffset now, int years)
    {
        var random = new SecureRandom();
        var generator = new X509V3CertificateGenerator();
        var subject = new X509Name([X509Name.CN], [name]);
        generator.SetSerialNumber(new Org.BouncyCastle.Math.BigInteger(127, random).Add(Org.BouncyCastle.Math.BigInteger.One));
        generator.SetIssuerDN(subject);
        generator.SetSubjectDN(subject);
        generator.SetNotBefore(now.AddDays(-1).UtcDateTime);
        generator.SetNotAfter(now.AddYears(years).UtcDateTime);
        generator.SetPublicKey(key.PublicKey);
        return new CertificateChain([generator.Generate(new Asn1SignatureFactory(key.CertificateAlgorithm, key.Key, random))]);
    }

    public bool BelongsTo(PrivateKey key) => certificates[0].GetPublicKey().Equals(key.PublicKey);

    public IReadOnlyList<ReadOnlyMemory<byte>> Export() => [.. certificates.Select(certificate => (ReadOnlyMemory<byte>)certificate.GetEncoded())];

    public string PrintPublicKey() => PemEncoding.WriteString("PUBLIC KEY", certificates[0].CertificateStructure.SubjectPublicKeyInfo.GetDerEncoded());

    public string Print() => string.Join('\n', this.Export().Select(certificate => PemEncoding.WriteString("CERTIFICATE", certificate.Span)));
}
