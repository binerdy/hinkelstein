using System.Security.Cryptography;
using System.Text;

namespace Hinkelstein.Core.Foundation.Cryptography;

internal static class SealedBox
{
    private const byte Version = 1;
    private const int SaltSize = 32;
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private const int HeaderSize = 1 + SaltSize;

    // A fresh key and nonce per box: AES-GCM fails badly if a nonce ever repeats under one key.
    public static byte[] Seal(ReadOnlySpan<byte> key, ReadOnlySpan<byte> plaintext, string context)
    {
        var box = new byte[HeaderSize + plaintext.Length + TagSize];
        box[0] = Version;
        var salt = box.AsSpan(1, SaltSize);
        RandomNumberGenerator.Fill(salt);

        using var material = DeriveMaterial(key, salt);
        using var aes = new AesGcm(material.Span[..KeyDerivation.KeySize], TagSize);
        aes.Encrypt(
            material.Span[KeyDerivation.KeySize..],
            plaintext,
            box.AsSpan(HeaderSize, plaintext.Length),
            box.AsSpan(HeaderSize + plaintext.Length),
            Encoding.UTF8.GetBytes(context));
        return box;
    }

    public static SecretBytes Open(ReadOnlySpan<byte> key, ReadOnlySpan<byte> box, string context)
    {
        if (box.Length < HeaderSize + TagSize || box[0] != Version)
        {
            throw new CryptographicException("This is not a sealed box of a known version.");
        }

        using var material = DeriveMaterial(key, box.Slice(1, SaltSize));
        using var aes = new AesGcm(material.Span[..KeyDerivation.KeySize], TagSize);
        var plaintext = GC.AllocateUninitializedArray<byte>(box.Length - HeaderSize - TagSize, pinned: true);
        aes.Decrypt(
            material.Span[KeyDerivation.KeySize..],
            box[HeaderSize..^TagSize],
            box[^TagSize..],
            plaintext,
            Encoding.UTF8.GetBytes(context));
        return SecretBytes.TakeOver(plaintext);
    }

    private static SecretBytes DeriveMaterial(ReadOnlySpan<byte> key, ReadOnlySpan<byte> salt) =>
        KeyDerivation.Derive(key, "hinkelstein/sealed-box/v1", KeyDerivation.KeySize + NonceSize, salt);
}
