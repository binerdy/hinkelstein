using Hinkelstein.Core.Foundation.SecurityKeys;

namespace Hinkelstein.Core.Vaults;

// The vault opens for a single deed. What stays open for the person looking at it is the list of names, without any key.
public sealed class VaultDoor(Vault vault, ISecurityKey securityKey) : IDisposable
{
    public event EventHandler? Changed;

    public Vault Vault => vault;

    public OpenVault? Open { get; private set; }

    // Another device changed something, and reading it takes the YubiKey.
    public bool HasNews { get; private set; }

    public async Task<OpenVault> UnlockAsync(CancellationToken cancellation)
    {
        var opened = await vault.UnlockAsync(new YubiKeyOpener(securityKey), cancellation).ConfigureAwait(true);
        opened.Keys.NoteFirmware();
        return this.Enter(opened);
    }

    public OpenVault Enter(OpenVault opened)
    {
        // Something may have arrived since it was read, and its notice ends here.
        if (!opened.IsResting && !opened.IsOutdated)
        {
            opened.Refresh();
        }

        this.Open?.Dispose();
        this.Open = opened;
        this.HasNews = false;
        this.Changed?.Invoke(this, EventArgs.Empty);
        return opened;
    }

    // Fails if somebody locked the vault in the meantime. The opening itself confirms the deed.
    public async Task<Confirmation> WakeAsync(IVaultOpener opener, CancellationToken cancellation)
    {
        var opened = await vault.UnlockAsync(opener, cancellation).ConfigureAwait(true);
        if (this.Open is null)
        {
            opened.Dispose();
            throw new OperationCanceledException("The vault was locked.");
        }

        this.Enter(opened);
        return new Confirmation();
    }

    public void Rest() => this.Open?.Rest();

    public void NoteNews()
    {
        this.HasNews = true;
        this.Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Lock()
    {
        this.Open?.Dispose();
        this.Open = null;
        this.HasNews = false;
        this.Changed?.Invoke(this, EventArgs.Empty);
    }

    // Asks for the YubiKey even while the vault is open, so no program can ride on the user's unlock.
    public async Task<T> UseOnceAsync<T>(Func<OpenVault, Task<T>> use, CancellationToken cancellation)
    {
        var opened = await vault.UnlockAsync(new YubiKeyOpener(securityKey), cancellation).ConfigureAwait(true);
        try
        {
            return await use(opened).ConfigureAwait(true);
        }
        finally
        {
            this.Close(opened);
        }
    }

    public void Dispose() => this.Lock();

    // While the list is open, what was just read makes it up to date.
    private void Close(OpenVault opened)
    {
        if (this.Open is { IsResting: true } && !opened.IsOutdated)
        {
            opened.Refresh();
            opened.Rest();
            this.Enter(opened);
            return;
        }

        opened.Dispose();
        if (this.Open is { IsResting: false } open)
        {
            open.Refresh();
        }
    }
}
