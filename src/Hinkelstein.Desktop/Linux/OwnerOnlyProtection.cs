using System.Security.Cryptography;
using Hinkelstein.Core.Vaults;

namespace Hinkelstein.Desktop.Linux;

// Linux has no key store that is always there, so file permissions keep other accounts out.
internal sealed class OwnerOnlyProtection(string folder) : IDeviceProtection
{
    private const int NonceSize = 12;
    private const int TagSize = 16;

    private string KeyPath => Path.Combine(folder, "device.key");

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

    private byte[] LoadKey()
    {
        if (File.Exists(this.KeyPath))
        {
            return File.ReadAllBytes(this.KeyPath);
        }

        Directory.CreateDirectory(folder);
        var key = RandomNumberGenerator.GetBytes(32);
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
        if (!OperatingSystem.IsWindows())
        {
            options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        }

        using var file = new FileStream(this.KeyPath, options);
        file.Write(key);
        return key;
    }
}
