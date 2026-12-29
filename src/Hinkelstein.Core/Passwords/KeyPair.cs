using System.Security.Cryptography;
using Hinkelstein.Core.Foundation.Cryptography;
using Hinkelstein.Core.Foundation.Ssh;

namespace Hinkelstein.Core.Passwords;

public sealed record KeyPair(string PrivateKey, string PublicKey)
{
    // An app can never change its key, so the certificate has to outlive it.
    private const int CertificateYears = 50;

    public string Certificate { get; init; } = string.Empty;

    public static KeyPair Create(KeyPairKind kind)
    {
        var key = kind switch
        {
            KeyPairKind.Rsa4096 => Foundation.Cryptography.PrivateKey.CreateRsa(),
            KeyPairKind.P256 => Foundation.Cryptography.PrivateKey.CreateP256(),
            _ => Foundation.Cryptography.PrivateKey.CreateEd25519(),
        };
        return new KeyPair(key.PrintPrivate(), key.PrintPublic());
    }

    // Throws CryptographicException if the password is wrong.
    public static KeyPair Import(ReadOnlySpan<byte> file, string password)
    {
        var (key, certificates) = KeyStoreFile.Read(file, password);
        return new KeyPair(key.PrintPrivate(), key.PrintPublic()) { Certificate = certificates.Print() };
    }

    public static string CreateCertificate(string privateKey, string name, DateTimeOffset now) =>
        CertificateChain.CreateSelfSigned(Foundation.Cryptography.PrivateKey.Read(privateKey), name, now, CertificateYears).Print();

    // Null if the text holds no certificate.
    public static DateTimeOffset? ExpiryOf(string certificate)
    {
        try
        {
            return certificate.Length > 0 ? CertificateChain.Read(certificate).ExpiresAt : null;
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    // The one-line form that servers and Git hosts ask for.
    public static string PrintForSsh(string privateKey) => new SshKey(Foundation.Cryptography.PrivateKey.Read(privateKey)).PrintPublic();
}
