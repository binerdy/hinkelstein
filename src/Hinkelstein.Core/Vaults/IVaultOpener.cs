using Hinkelstein.Core.Keys;

namespace Hinkelstein.Core.Vaults;

public interface IVaultOpener
{
    internal Task<OpenedSlot> OpenSlotAsync(VaultLock vaultLock, CancellationToken cancellation);
}
