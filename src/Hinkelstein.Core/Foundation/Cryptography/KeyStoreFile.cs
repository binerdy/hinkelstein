using System.Security.Cryptography;
using Org.BouncyCastle.Pkcs;

namespace Hinkelstein.Core.Foundation.Cryptography;

// PKCS#12, the format of .p12 and .pfx files and of the keystores that Java and Android tools create.
internal static class KeyStoreFile
{
    public static (PrivateKey Key, CertificateChain Certificates) Read(ReadOnlySpan<byte> file, string password)
    {
        try
        {
            using var source = new MemoryStream(file.ToArray());
            var store = new Pkcs12StoreBuilder().Build();
            store.Load(source, password.ToCharArray());
            var names = store.Aliases.Where(store.IsKeyEntry).ToList();
            return names is [var name] && store.GetCertificateChain(name) is { Length: > 0 } chain
                ? (PrivateKey.From(store.GetKey(name).Key), new CertificateChain([.. chain.Select(entry => entry.Certificate)]))
                : throw new CryptographicException("The file must contain exactly one key with its certificate.");
        }
        catch (Exception exception) when (exception is IOException or ArgumentException or InvalidOperationException or InvalidCastException)
        {
            throw new CryptographicException("The file cannot be opened. Is the password right?", exception);
        }
    }
}
