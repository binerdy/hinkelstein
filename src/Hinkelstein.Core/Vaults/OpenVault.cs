using Hinkelstein.Core.Devices;
using Hinkelstein.Core.Keys;
using Hinkelstein.Core.Passwords;
using Hinkelstein.Core.Sharing;

namespace Hinkelstein.Core.Vaults;

public sealed class OpenVault : IDisposable
{
    internal OpenVault(VaultSession session)
    {
        this.Session = session;
        this.Profile = new UserProfile(session);
        this.Databases = new DatabaseShelf(session);
        this.Keys = new KeyManager(session);
        this.Devices = new DeviceList(session);
        this.Sharing = new SharingDesk(session, this.Devices);
        this.Refresh();
    }

    // True after another device changed the YubiKeys; the vault then has to be unlocked again.
    public bool IsOutdated => this.Session.IsOutdated;

    // Only names are left; everything else needs the YubiKey again.
    public bool IsResting => this.Session.IsResting;

    public UserProfile Profile { get; }

    public DatabaseShelf Databases { get; }

    public KeyManager Keys { get; }

    public DeviceList Devices { get; }

    public SharingDesk Sharing { get; }

    internal VaultSession Session { get; }

    public Task<Confirmation> ConfirmAsync(IVaultOpener opener, CancellationToken cancellation) =>
        this.Session.ConfirmAsync(opener, cancellation);

    // Brings in what a sync delivered while the vault was locked or open.
    public void Refresh()
    {
        this.Session.Keyring.Records.Refresh();
        this.Sharing.AcceptInvitations();
        this.Session.OpenDatabases();
        foreach (var database in this.Session.Databases)
        {
            this.Session.Refresh(database);
            database.IntroduceMe(this.Profile.UserName);
        }

        this.Devices.UpdateLinks();
    }

    public void Rest() => this.Session.Rest();

    public void Dispose() => this.Session.Dispose();
}
