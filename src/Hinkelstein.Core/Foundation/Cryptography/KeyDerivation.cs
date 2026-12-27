using System.Security.Cryptography;
using System.Text;

namespace Hinkelstein.Core.Foundation.Cryptography;

internal static class KeyDerivation
{
    public const int KeySize = 32;

    public static SecretBytes Derive(ReadOnlySpan<byte> secret, string purpose, int length = KeySize, ReadOnlySpan<byte> salt = default)
    {
        Span<byte> output = stackalloc byte[length];
        HKDF.DeriveKey(HashAlgorithmName.SHA512, secret, output, salt, Encoding.UTF8.GetBytes(purpose));
        return SecretBytes.TakeOver(output);
    }
}
