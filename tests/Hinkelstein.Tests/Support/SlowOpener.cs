using Hinkelstein.Core.Foundation.SecurityKeys;
using Hinkelstein.Core.Keys;
using Hinkelstein.Core.Vaults;

namespace Hinkelstein.Tests.Support;

// Answers on another thread, as a real YubiKey does.
internal sealed class SlowOpener(ISecurityKey securityKey) : IVaultOpener
{
    private readonly IVaultOpener opener = new YubiKeyOpener(securityKey);

    Task<OpenedSlot> IVaultOpener.OpenSlotAsync(VaultLock vaultLock, CancellationToken cancellation) =>
        Task.Run(
            async () =>
            {
                await Task.Delay(20, cancellation);
                return await this.opener.OpenSlotAsync(vaultLock, cancellation);
            },
            cancellation);
}
