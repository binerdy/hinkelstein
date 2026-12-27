using Hinkelstein.Core.Devices;
using Hinkelstein.Core.Foundation.SecurityKeys;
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
        this.Sharing = new SharingDesk(session);
        this.Refresh();
    }

    // True after another device changed the YubiKeys; the vault then has to be unlocked again.
    public bool IsOutdated => this.Session.IsOutdated;

    public UserProfile Profile { get; }

    public DatabaseShelf Databases { get; }

    public KeyManager Keys { get; }

    public DeviceList Devices { get; }

    public SharingDesk Sharing { get; }

    internal VaultSession Session { get; }

    public Task<Confirmation> ConfirmAsync(ISecurityKey securityKey, CancellationToken cancellation) =>
        this.Session.ConfirmAsync(securityKey, cancellation);

    // Brings in what a sync delivered while the vault was locked or open.
    public void Refresh()
    {
        this.Session.Keyring.Records.Refresh();
        this.Sharing.AcceptInvitations();
        this.Session.OpenDatabases();
        foreach (var database in this.Session.Databases)
        {
            database.Records.Refresh();
            database.IntroduceMe(this.Profile.UserName);
        }

        this.Devices.UpdateLinks();
    }

    public void Dispose() => this.Session.Dispose();
}
