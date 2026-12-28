using System.Security.Cryptography;

namespace Hinkelstein.Core.Vaults;

// For systems that keep a key for the app but do not encrypt with it themselves.
public abstract class StoredKeyProtection : IDeviceProtection
{
    protected const int KeySize = 32;

    private const int NonceSize = 12;
    private const int TagSize = 16;

    public ReadOnlyMemory<byte> Protect(ReadOnlySpan<byte> plaintext)
    {
        using var aes = new AesGcm(this.LoadKey(), TagSize);
        var box = new byte[NonceSize + TagSize + plaintext.Length];
        RandomNumberGenerator.Fill(box.AsSpan(0, NonceSize));
        aes.Encrypt(box.AsSpan(0, NonceSize), plaintext, box.AsSpan(NonceSize + TagSize), box.AsSpan(NonceSize, TagSize));
        return box;
    }

    public ReadOnlyMemory<byte> Unprotect(ReadOnlySpan<byte> ciphertext)
    {
        using var aes = new AesGcm(this.LoadKey(), TagSize);
        var plaintext = new byte[ciphertext.Length - NonceSize - TagSize];
        aes.Decrypt(ciphertext[..NonceSize], ciphertext[(NonceSize + TagSize)..], ciphertext.Slice(NonceSize, TagSize), plaintext);
        return plaintext;
    }

    // Creates the key if there is none yet.
    protected abstract byte[] LoadKey();
}
