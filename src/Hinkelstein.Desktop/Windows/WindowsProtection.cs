using System.Runtime.Versioning;
using System.Security.Cryptography;
using Hinkelstein.Core.Vaults;

namespace Hinkelstein.Desktop.Windows;

[SupportedOSPlatform("windows")]
internal sealed class WindowsProtection : IDeviceProtection
{
    private static readonly byte[] Purpose = "hinkelstein/device"u8.ToArray();

    public ReadOnlyMemory<byte> Protect(ReadOnlySpan<byte> plaintext) =>
        ProtectedData.Protect(plaintext.ToArray(), Purpose, DataProtectionScope.CurrentUser);

    public ReadOnlyMemory<byte> Unprotect(ReadOnlySpan<byte> ciphertext) =>
        ProtectedData.Unprotect(ciphertext.ToArray(), Purpose, DataProtectionScope.CurrentUser);
}
