using System.Security.Cryptography;
using Hinkelstein.Core.Foundation.Cryptography;
using Org.BouncyCastle.Crypto.Parameters;

namespace Hinkelstein.Core.Foundation.Ssh;

internal sealed class SshKey(PrivateKey key)
{
    private const uint WantsSha512 = 4;

    public ReadOnlyMemory<byte> PublicKey { get; } = Describe(key);

    public string PrintPublic() => $"{new SshReader(this.PublicKey).Text()} {Convert.ToBase64String(this.PublicKey.Span)}";

    // SHA-1 signatures, which old servers ask for by leaving the flags empty, are answered with SHA-256.
    public byte[] Sign(ReadOnlySpan<byte> message, uint flags)
    {
        switch (key.Key)
        {
            case RsaPrivateCrtKeyParameters:
                var (name, algorithm) = (flags & WantsSha512) != 0 ? ("rsa-sha2-512", "SHA-512withRSA") : ("rsa-sha2-256", "SHA-256withRSA");
                return new SshWriter().Text(name).Bytes(key.Sign(algorithm, message)).ToArray();
            case Ed25519PrivateKeyParameters:
                return new SshWriter().Text("ssh-ed25519").Bytes(key.Sign("Ed25519", message)).ToArray();
            default:
                var signature = key.Sign($"SHA-{HashBitsOf(key)}withPLAIN-ECDSA", message);
                var half = signature.Length / 2;
                var numbers = new SshWriter().Whole(signature.AsSpan(0, half)).Whole(signature.AsSpan(half)).ToArray();
                return new SshWriter().Text($"ecdsa-sha2-nistp{key.CurveBits}").Bytes(numbers).ToArray();
        }
    }

    private static byte[] Describe(PrivateKey key) => key.PublicKey switch
    {
        RsaKeyParameters rsa => new SshWriter().Text("ssh-rsa")
            .Whole(rsa.Exponent.ToByteArrayUnsigned()).Whole(rsa.Modulus.ToByteArrayUnsigned()).ToArray(),
        Ed25519PublicKeyParameters edwards => new SshWriter().Text("ssh-ed25519").Bytes(edwards.GetEncoded()).ToArray(),
        ECPublicKeyParameters curve => new SshWriter().Text($"ecdsa-sha2-nistp{key.CurveBits}").Text($"nistp{key.CurveBits}")
            .Bytes(curve.Q.GetEncoded(compressed: false)).ToArray(),
        _ => throw new CryptographicException("SSH does not know this kind of key."),
    };

    private static int HashBitsOf(PrivateKey key) => key.CurveBits == 521 ? 512 : key.CurveBits;
}
