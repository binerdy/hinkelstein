using System.Text;
using Hinkelstein.Core.Foundation.Cryptography;
using Hinkelstein.Core.Foundation.Identity;
using Hinkelstein.Core.Foundation.Networking;
using Hinkelstein.Core.Keys;
using Hinkelstein.Core.Passwords;
using Hinkelstein.Core.Vaults;

namespace Hinkelstein.Core.Devices;

public sealed class DeviceList
{
    private readonly VaultSession session;

    internal DeviceList(VaultSession session)
    {
        this.session = session;
        this.RegisterThisDevice();
    }

    public LinkedDevice ThisDevice => this.Describe(this.Known.First(device => device.Certificate.Device == this.Me));

    public IReadOnlyList<LinkedDevice> Mine => [.. this.Linked.Where(device => device.IsMine)];

    public IReadOnlyList<LinkedDevice> OfFriends => [.. this.Linked.Where(device => !device.IsMine)];

    // Removed devices of mine that have not deleted their copy yet, as far as this device knows.
    public IReadOnlyList<string> StillWithCopy => [.. this.session.Device.Dismissed.Where(dismissed => !dismissed.IsErased).Select(dismissed => dismissed.Link.DeviceName)];

    private string Me => this.session.Own.Identity.Id;

    private IEnumerable<KeyringDevice> Known => this.session.Keyring.Devices.Where(device => !device.IsRemoved);

    private IEnumerable<LinkedDevice> Linked => this.Known.Where(device => device.Certificate.Device != this.Me).Select(this.Describe);

    public void Rename(string device, string name)
    {
        this.Change(device, known => known with { Name = name.Trim() });
        if (device == this.Me)
        {
            this.session.Device.Rename(name.Trim());
        }
    }

    // Null means all databases, including future ones.
    public void ChooseDatabases(string device, IReadOnlyList<string>? databases, Confirmation confirmation)
    {
        confirmation.Use();
        this.Change(device, known => known with { Databases = databases });
        this.UpdateLinks();
    }

    // The device deletes its copy when it meets one of mine. A lost one may never do so, so everything written from now on uses keys it never sees.
    public void Remove(string device, Confirmation confirmation)
    {
        confirmation.Use();
        var isMine = this.Known.First(known => known.Certificate.Device == device).Certificate.Person == this.session.Person.Id;
        if (isMine)
        {
            this.session.ReplaceLock(this.session.Vault.Lock.Slots, withNewKey: true);
        }

        var farewell = isMine ? Farewell.Sign(this.session.Person, device, this.session.Vault.Lock.Version) : null;
        this.Change(device, known => known with { IsRemoved = true, Farewell = farewell });
        foreach (var database in this.session.Databases.Where(database => database.IsMine))
        {
            var member = database.Members.Current.FirstOrDefault(member => member.Device == device);
            if (member is not null)
            {
                database.Members.Dismiss(member);
            }

            if (isMine || member is not null)
            {
                this.session.RotateKeys(database);
            }
        }

        this.UpdateLinks();
    }

    internal static Link CreateLink(
        Certificate certificate, LinkIntroduction introduction, SecureChannel channel, IReadOnlyList<string> databases)
    {
        using var beacon = channel.Export("beacon");
        return new Link(certificate, introduction.DeviceName, introduction.PersonName, beacon.Span.ToArray(), databases);
    }

    internal LinkedDevice Add(Certificate certificate, LinkIntroduction introduction, SecureChannel channel)
    {
        this.session.Device.SaveLink(CreateLink(certificate, introduction, channel, []));
        this.session.Keyring.StoreDevice(new KeyringDevice(
            certificate, introduction.DeviceName, introduction.PersonName, null, IsRemoved: false));
        this.UpdateLinks();
        return this.Linked.First(device => device.Id == certificate.Device);
    }

    internal LinkWelcome Welcome(Certificate other) =>
        new(IsAgreed: true, VaultLock: other.Person == this.session.Person.Id ? this.session.Vault.Lock : null);

    // At once and not with the first sync: with these keys, a removed device that is linked again no longer obeys an old farewell.
    internal void TakeOver(VaultLock? vaultLock)
    {
        if (vaultLock is not null)
        {
            this.session.Vault.ReceiveLock(vaultLock);
        }
    }

    internal void UpdateLinks()
    {
        foreach (var device in this.session.Keyring.Devices.Where(device => device.Certificate.Device != this.Me).ToList())
        {
            var id = device.Certificate.Device;
            var isMine = device.Certificate.Person == this.session.Person.Id;
            var link = this.session.Device.FindLink(id) ?? (isMine ? this.LinkToOwnDevice(device) : null);
            if (device.IsRemoved)
            {
                this.Dismiss(device, link);
            }
            else if (link is not null)
            {
                this.session.Device.SaveLink(link with
                {
                    DeviceName = device.Name,
                    Databases = isMine ? this.DatabasesForOwn(device) : this.DatabasesForFriend(device),
                });
            }
        }
    }

    private static bool MayHave(Database database, KeyringDevice friend) =>
        database.Owner == friend.Certificate.Person
        || database.Members.Current.Any(member => member.Device == friend.Certificate.Device);

    private void Dismiss(KeyringDevice device, Link? link)
    {
        var id = device.Certificate.Device;
        var known = this.session.Device.FindDismissed(id);
        if (known?.IsErased == true && device.Farewell is not null)
        {
            this.Change(id, removed => removed with { Farewell = null });
            this.session.Device.RemoveLink(id);
        }
        else if (device.Farewell is null || link is null)
        {
            this.session.Device.RemoveLink(id);
        }
        else if (known is null)
        {
            this.session.Device.Dismiss(new DismissedDevice(link with { DeviceName = device.Name, Databases = [] }, device.Farewell));
        }
    }

    private List<string> DatabasesForOwn(KeyringDevice device) =>
        [this.session.Vault.Id, .. this.session.Keyring.Databases
            .Select(database => database.Id)
            .Where(id => device.Databases?.Contains(id) ?? true)];

    private List<string> DatabasesForFriend(KeyringDevice friend) =>
        [.. this.session.Databases.Where(database => MayHave(database, friend)).Select(database => database.Id)];

    // Both of my devices know my secret, so they can agree on a beacon key without ever having met.
    private Link LinkToOwnDevice(KeyringDevice device)
    {
        var pair = string.Join('|', new[] { this.Me, device.Certificate.Device }.Order(StringComparer.Ordinal));
        using var beacon = KeyDerivation.Derive(
            this.session.Person.Seed, "hinkelstein/beacon/v1", KeyDerivation.KeySize, Encoding.UTF8.GetBytes(pair));
        return new Link(device.Certificate, device.Name, device.PersonName, beacon.Span.ToArray(), []);
    }

    private void RegisterThisDevice()
    {
        if (this.session.Keyring.Devices.All(device => device.Certificate.Device != this.Me))
        {
            this.session.Keyring.StoreDevice(new KeyringDevice(
                this.session.Own.Identity.Certificate, this.session.Device.Name, string.Empty, null, IsRemoved: false));
        }
    }

    private void Change(string device, Func<KeyringDevice, KeyringDevice> change) =>
        this.session.Keyring.StoreDevice(change(this.session.Keyring.Devices.First(known => known.Certificate.Device == device)));

    private LinkedDevice Describe(KeyringDevice device)
    {
        var link = this.session.Device.FindLink(device.Certificate.Device);
        return new LinkedDevice(
            device.Certificate.Device,
            Fingerprint.Shorten(device.Certificate.Device),
            device.Name,
            device.Certificate.Person == this.session.Person.Id,
            device.Certificate.Person,
            string.IsNullOrEmpty(device.PersonName) ? Fingerprint.Shorten(device.Certificate.Person) : device.PersonName,
            device.Databases,
            link?.LastSeen,
            link?.AppVersion ?? string.Empty);
    }
}
