using System.Security.Cryptography;
using Hinkelstein.Core.Foundation.Cryptography;

namespace Hinkelstein.Core.Keys;

internal static class SlotKey
{
    private const int CodeSize = 32;
    private const int ChecksumSize = 3;

    public static HybridEncryptionKey FromYubiKey(SecretBytes secret) => From(secret.Span, "hinkelstein/slot/yubikey/v1");

    public static HybridEncryptionKey FromRecoveryCode(SecretBytes code) => From(code.Span, "hinkelstein/slot/recovery-code/v1");

    public static string Print(SecretBytes code) =>
        Fingerprint.Group(Fingerprint.Encode([.. code.Span, .. ChecksumOf(code.Span)]));

    public static SecretBytes? Parse(string text)
    {
        var bytes = Fingerprint.Decode(text, CodeSize + ChecksumSize);
        return bytes is not null && ChecksumOf(bytes.AsSpan(0, CodeSize)).SequenceEqual(bytes.AsSpan(CodeSize))
            ? SecretBytes.CopyOf(bytes.AsSpan(0, CodeSize))
            : null;
    }

    private static ReadOnlySpan<byte> ChecksumOf(ReadOnlySpan<byte> code) => SHA256.HashData(code).AsSpan(0, ChecksumSize);

    private static HybridEncryptionKey From(ReadOnlySpan<byte> secret, string purpose)
    {
        using var seed = KeyDerivation.Derive(secret, purpose);
        return HybridEncryptionKey.FromSeed(seed.Span);
    }
}
