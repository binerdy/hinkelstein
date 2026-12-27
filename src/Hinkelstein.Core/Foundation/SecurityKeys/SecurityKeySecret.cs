using Hinkelstein.Core.Foundation.Cryptography;

namespace Hinkelstein.Core.Foundation.SecurityKeys;

public sealed record SecurityKeySecret(ReadOnlyMemory<byte> Credential, SecretBytes Secret) : IDisposable
{
    public void Dispose() => this.Secret.Dispose();
}
