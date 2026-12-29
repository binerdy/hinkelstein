using System.Security.Cryptography;
using Hinkelstein.Core.Vaults;

namespace Hinkelstein.Desktop.Linux;

// Linux has no key store that is always there, so file permissions keep other accounts out.
internal sealed class OwnerOnlyProtection(string folder) : StoredKeyProtection
{
    private string KeyPath => Path.Combine(folder, "device.key");

    protected override byte[] LoadKey()
    {
        if (File.Exists(this.KeyPath))
        {
            return File.ReadAllBytes(this.KeyPath);
        }

        Directory.CreateDirectory(folder);
        var key = RandomNumberGenerator.GetBytes(KeySize);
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
