using Hinkelstein.Core.Foundation.Ssh;

namespace Hinkelstein.Core.Passwords;

public sealed record KeyPair(string PrivateKey, string PublicKey)
{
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

    // The one-line form that servers and Git hosts ask for.
    public static string PrintForSsh(string privateKey) => new SshKey(Foundation.Cryptography.PrivateKey.Read(privateKey)).PrintPublic();
}
