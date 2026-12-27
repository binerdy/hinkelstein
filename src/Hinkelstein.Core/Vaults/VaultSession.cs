using Hinkelstein.Core.Devices;
using Hinkelstein.Core.Foundation.Identity;
using Hinkelstein.Core.Foundation.Records;
using Hinkelstein.Core.Foundation.Storage;
using Hinkelstein.Core.Keys;
using Hinkelstein.Core.Passwords;
using Hinkelstein.Core.Sharing;

namespace Hinkelstein.Core.Vaults;

// What the features of an open vault share. Lives only between unlock and lock.
internal sealed class VaultSession(Vault vault, KeyChain keyringKeys) : IDisposable
{
    private readonly Dictionary<string, Database> databases = [];
    private string lockVersion = vault.Lock.Version;

    public Vault Vault => vault;

    public VaultPlace Place => vault.Place;

    public LocalDevice Device => vault.Device;

    public OwnDevice Own { get; } = new(vault.Device.Identity, new StampClock(vault.Place.Time, vault.Device.Identity.Id));

    public Keyring Keyring { get; private set; } = null!;

    public PersonIdentity Person { get; private set; } = null!;

    public (string Slot, string? Firmware) OpenedBy { get; init; }

    public bool IsOutdated => this.lockVersion != vault.Lock.Version;

    public IReadOnlyCollection<Database> Databases => this.databases.Values;

    public void Start(PersonIdentity? newPerson = null)
    {
        this.Keyring = new Keyring(new RecordDatabase(vault.KeyringFiles, keyringKeys, this.Own.Identity, this.Own.Clock, (_, _) => true));
        if (newPerson is not null)
        {
            this.Keyring.StorePerson(newPerson);
        }

        this.Person = newPerson ?? this.Keyring.LoadPerson();
        this.OpenDatabases();
    }

    public Database? FindDatabase(string id) => this.databases.GetValueOrDefault(id);

    public void OpenDatabases()
    {
        var known = this.Keyring.Databases.ToList();
        foreach (var database in known.Where(database => !this.databases.ContainsKey(database.Id) && vault.HasDatabase(database.Id)))
        {
            this.Open(database.Id, database.Owner);
        }

        foreach (var removed in this.Keyring.RemovedDatabases.Where(vault.HasDatabase).ToList())
        {
            this.Close(removed);
            vault.DeleteFiles(removed);
        }
    }

    public Database Open(string id, string owner)
    {
        var database = new Database(vault.FilesOf(id), this.Keyring.LoadKeys(id), owner, this.Own);
        this.databases[id] = database;
        return database;
    }

    public void Close(string id)
    {
        if (this.databases.Remove(id, out var database))
        {
            database.Dispose();
        }
    }

    public void RotateKeys(Database database)
    {
        database.Records.Keys.Rotate(this.Place.Time);
        this.Keyring.StoreKeys(database.Id, database.Records.Keys.Export());
        this.InviteMembers(database);
    }

    public void InviteMembers(Database database)
    {
        foreach (var member in database.Members.Current.DistinctBy(member => member.Person))
        {
            vault.SaveInvitation(Invitation.Create(
                database.Id, database.Records.Keys, member.Certificate, this.Person, this.Own.Identity.Certificate));
        }
    }

    // A lock received meanwhile may hold keys this session never saw; writing ours over it would lose them.
    public void ReplaceLock(IEnumerable<KeySlot> slots)
    {
        if (this.IsOutdated)
        {
            throw new InvalidOperationException("The keys changed on another device. Unlock the vault again.");
        }

        vault.SaveLock(vault.Lock.Replace(slots, keyringKeys));
        this.lockVersion = vault.Lock.Version;
    }

    public LinkIntroduction Introduce() => new(vault.Device.Name, this.Keyring.UserName, vault.Device.Identity.Certificate);

    public void RotateKeyringKey() => keyringKeys.Rotate(this.Place.Time);

    public async Task<Confirmation> ConfirmAsync(IVaultOpener opener, CancellationToken cancellation)
    {
        var (keys, _) = await vault.OpenLockAsync(opener, cancellation).ConfigureAwait(false);
        keys.Dispose();
        return new Confirmation();
    }

    public void Dispose()
    {
        foreach (var database in this.databases.Values)
        {
            database.Dispose();
        }

        this.Keyring.Dispose();
        this.Person.Dispose();
    }
}
