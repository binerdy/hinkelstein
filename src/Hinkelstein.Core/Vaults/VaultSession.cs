using Hinkelstein.Core.Devices;
using Hinkelstein.Core.Foundation.Identity;
using Hinkelstein.Core.Foundation.Records;
using Hinkelstein.Core.Foundation.Storage;
using Hinkelstein.Core.Keys;
using Hinkelstein.Core.Passwords;
using Hinkelstein.Core.Sharing;

namespace Hinkelstein.Core.Vaults;

// What the features of an open vault share. Lives only between unlock and lock.
internal sealed class VaultSession(Vault vault, OpenedLock opened) : IDisposable
{
    private readonly Dictionary<string, Database> databases = [];
    private readonly HashSet<string> damaged = [];
    private string lockVersion = vault.Lock.Version;
    private PersonIdentity? person;

    public Vault Vault => vault;

    public VaultPlace Place => vault.Place;

    public LocalDevice Device => vault.Device;

    public OwnDevice Own { get; } = new(vault.Device.Identity, new StampClock(vault.Place.Time, vault.Device.Identity.Id));

    public Keyring Keyring { get; private set; } = null!;

    public PersonIdentity Person
    {
        get => this.person ?? throw new InvalidOperationException("This needs the YubiKey.");
        private set => this.person = value;
    }

    public string PersonId => this.Own.Identity.Person;

    public bool IsResting { get; private set; }

    public OpenedLock OpenedBy => opened;

    public bool IsOutdated => this.lockVersion != vault.Lock.Version;

    public IReadOnlyCollection<Database> Databases => this.databases.Values;

    public IReadOnlyCollection<string> DamagedDatabases => this.damaged;

    public void Start(PersonIdentity? newPerson = null)
    {
        this.Keyring = new Keyring(new RecordDatabase(
            vault.KeyringFiles, opened.Keys, this.Own.Identity, this.Own.Clock, new SoleRights(this.Own.Identity.Person)));
        if (newPerson is not null)
        {
            this.Keyring.StorePerson(newPerson);
        }

        this.Person = newPerson ?? this.Keyring.LoadPerson();
        if (opened.Pending is { } pending)
        {
            vault.MergeLock(pending, opened.Keys, this.Person);
            this.lockVersion = vault.Lock.Version;
        }

        this.OpenDatabases();
    }

    public Database? FindDatabase(string id) => this.databases.GetValueOrDefault(id);

    public void OpenDatabases()
    {
        this.damaged.Clear();
        foreach (var database in this.Keyring.Databases.ToList())
        {
            vault.Device.RememberOwner(database.Id, database.Owner);
            if (!this.databases.ContainsKey(database.Id) && vault.HasDatabase(database.Id))
            {
                this.TryOpen(database);
            }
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
        vault.Device.RememberOwner(id, owner);
        return database;
    }

    public void Close(string id)
    {
        if (this.databases.Remove(id, out var database))
        {
            database.Dispose();
        }
    }

    // Another device of mine may have replaced the keys while this one was open.
    public void Refresh(Database database)
    {
        using var keys = this.Keyring.LoadKeys(database.Id);
        database.Records.Keys.Add(keys.Export());
        database.Records.Refresh();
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
    public void ReplaceLock(IEnumerable<KeySlot> slots, bool withNewKey = false)
    {
        if (this.IsOutdated)
        {
            throw new InvalidOperationException("The keys changed on another device. Unlock the vault again.");
        }

        if (withNewKey)
        {
            opened.Keys.Rotate(this.Place.Time);
        }

        vault.SaveLock(vault.Lock.Replace(slots, opened.Keys, this.Person));
        this.lockVersion = vault.Lock.Version;
    }

    public LinkIntroduction Introduce() => new(vault.Device.Name, this.Keyring.UserName, vault.Device.Identity.Certificate);

    public async Task<Confirmation> ConfirmAsync(IVaultOpener opener, CancellationToken cancellation)
    {
        var confirmed = await vault.OpenLockAsync(opener, cancellation).ConfigureAwait(false);
        confirmed.Keys.Dispose();
        return new Confirmation();
    }

    // The names stay for the list. Keys and secrets go, and only the YubiKey brings them back.
    public void Rest()
    {
        this.IsResting = true;
        foreach (var database in this.databases.Values)
        {
            database.Rest();
        }

        this.Keyring.Rest();
        this.person?.Dispose();
        this.person = null;
    }

    public void Dispose()
    {
        foreach (var database in this.databases.Values)
        {
            database.Dispose();
        }

        this.Keyring.Dispose();
        this.person?.Dispose();
    }

    // One damaged database must not lock the others away.
    private void TryOpen(KeyringDatabase database)
    {
        try
        {
            this.Open(database.Id, database.Owner);
        }
        catch (Exception exception) when (exception is InvalidDataException or System.Text.Json.JsonException)
        {
            this.damaged.Add(database.Id);
        }
    }
}
