using Hinkelstein.Core.Foundation.Cryptography;
using Hinkelstein.Core.Foundation.Records;

namespace Hinkelstein.Core.Keys;

internal sealed record OpenedSlot(string Id, HybridEncryptionKey Key, string? Firmware = null) : IDisposable
{
    public KeyChain Open(VaultLock vaultLock) => vaultLock.Open(this.Id, this.Key);

    public void Dispose() => this.Key.Dispose();
}
