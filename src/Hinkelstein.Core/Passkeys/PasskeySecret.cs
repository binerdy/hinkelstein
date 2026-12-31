using System.Buffers.Text;
using System.Security.Cryptography;

namespace Hinkelstein.Core.Passkeys;

// Gives an app a key of its own to encrypt with: the PRF extension of WebAuthn.
// The secret is random, because a quantum computer could work out the private key from the public one.
internal static class PasskeySecret
{
    private const int Size = 32;

    public static string Create() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(Size));

    public static PasskeyAnswer.Keys Derive(string secret, PasskeyExtensions.Input input) =>
        new(Derive(secret, input.First!), input.Second is null ? null : Derive(secret, input.Second));

    private static string Derive(string secret, string input)
    {
        var salt = SHA256.HashData([.. "WebAuthn PRF\0"u8, .. Base64Url.DecodeFromChars(input)]);
        return Base64Url.EncodeToString(HMACSHA256.HashData(Base64Url.DecodeFromChars(secret), salt));
    }
}
