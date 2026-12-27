using Hinkelstein.Core.Vaults;

namespace Hinkelstein.Tests.Support;

internal sealed class NoProtection : IDeviceProtection
{
    public ReadOnlyMemory<byte> Protect(ReadOnlySpan<byte> plaintext) => plaintext.ToArray();

    public ReadOnlyMemory<byte> Unprotect(ReadOnlySpan<byte> ciphertext) => ciphertext.ToArray();
}
