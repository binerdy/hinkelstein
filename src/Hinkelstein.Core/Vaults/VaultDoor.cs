using Hinkelstein.Core.Foundation.SecurityKeys;

namespace Hinkelstein.Core.Vaults;

// Either the vault is open for the person looking at it, or it opens for a single answer and closes again.
public sealed class VaultDoor(Vault vault, ISecurityKey securityKey) : IDisposable
{
    public Vault Vault => vault;

    public OpenVault? Open { get; private set; }

    public async Task<OpenVault> UnlockAsync(CancellationToken cancellation)
    {
        var opened = await vault.UnlockAsync(new YubiKeyOpener(securityKey), cancellation).ConfigureAwait(false);
        opened.Keys.NoteFirmware();
        return this.Enter(opened);
    }

    public OpenVault Enter(OpenVault opened)
    {
        this.Lock();
        this.Open = opened;
        return opened;
    }

    public void Lock()
    {
        this.Open?.Dispose();
        this.Open = null;
    }

    // Asks for the YubiKey even while the vault is open, so no program can ride on the user's unlock.
    public async Task<T> UseOnceAsync<T>(Func<OpenVault, Task<T>> use, CancellationToken cancellation)
    {
        var opened = await vault.UnlockAsync(new YubiKeyOpener(securityKey), cancellation).ConfigureAwait(true);
        using (opened)
        {
            var result = await use(opened).ConfigureAwait(true);
            this.Open?.Refresh();
            return result;
        }
    }

    public void Dispose() => this.Lock();
}
