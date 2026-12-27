using Hinkelstein.Core.Foundation.Cryptography;

namespace Hinkelstein.Core.Foundation.SecurityKeys;

public sealed record SecurityKeySecret(ReadOnlyMemory<byte> Credential, SecretBytes Secret, string? Firmware = null) : IDisposable
{
    public void Dispose() => this.Secret.Dispose();
}
