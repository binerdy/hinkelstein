using System.Security.Cryptography;
using System.Text.Json;
using Hinkelstein.Core.Foundation.Cryptography;
using Hinkelstein.Core.Foundation.Identity;
using Hinkelstein.Core.Foundation.Records;
using Hinkelstein.Core.Foundation.SecurityKeys;
using Hinkelstein.Core.Foundation.Storage;
using Hinkelstein.Core.Keys;
using Hinkelstein.Core.Sharing;

namespace Hinkelstein.Core.Vaults;

// The locked vault. It can sync and back up, because everything it touches stays encrypted.
public sealed class Vault : IDisposable
{
    private readonly Lock gate = new();
    private readonly Dictionary<string, SealedDatabase> files = [];

    private Vault(VaultPlace place, LocalDevice device, VaultLock vaultLock)
    {
        this.Place = place;
        this.Device = device;
        this.Lock = vaultLock;
    }

    // Another device of mine removed this one. The copy is gone, and whoever still holds the vault has to let go.
    public event EventHandler? Erased;

    public string Id => this.Lock.Vault;

    public string DeviceId => this.Device.Identity.Id;

    public string DeviceName => this.Device.Name;

    public IReadOnlyList<Link> Links => this.Device.Links;

    internal VaultPlace Place { get; }

    internal LocalDevice Device { get; }

    internal VaultLock Lock { get; private set; }

    internal DateTimeOffset ChangedAt =>
        new DirectoryInfo(this.Place.DatabasesFolder).EnumerateFiles("*", SearchOption.AllDirectories)
            .Append(new FileInfo(this.Place.LockPath))
            .Max(file => new DateTimeOffset(file.LastWriteTimeUtc));

    internal SealedDatabase KeyringFiles => this.FilesOf(this.Id);

    public static bool ExistsIn(VaultPlace place) => File.Exists(place.LockPath) && File.Exists(place.DevicePath);

    public static Vault Load(VaultPlace place) => new(place, LocalDevice.Load(place), ReadLock(place.LockPath)!);

    // The keys go first: without them, whatever a crash leaves behind can never be read.
    public static void DeleteFrom(VaultPlace place)
    {
        if (Directory.Exists(place.Folder))
        {
            File.Delete(place.LockPath);
            File.Delete(place.PendingLockPath);
            Directory.Delete(place.Folder, recursive: true);
        }
    }

    public static async Task<NewVault> CreateAsync(VaultPlace place, string deviceName, string keyName, ISecurityKey securityKey, CancellationToken cancellation)
    {
        RequireEmpty(place);
        var salt = RandomNumberGenerator.GetBytes(KeyDerivation.KeySize);
        var yubiKey = await KeySlots.EnrollAsync(keyName, salt, [], securityKey, place.Time, cancellation).ConfigureAwait(false);
        var (recovery, code) = KeySlots.CreateRecoveryCode(place.Time);

        var person = new PersonIdentity(SecretBytes.Random(KeyDerivation.KeySize));
        var keys = KeyChain.Create(place.Time);
        var seed = RandomNumberGenerator.GetBytes(KeyDerivation.KeySize);
        using var deviceKey = HybridSigningKey.FromSeed(seed);
        var device = LocalDevice.Create(place, seed, deviceName, person.Certify(deviceKey.PublicKey));
        var vault = new Vault(place, device, VaultLock.Create(Passwords.Database.NewId(), salt, [yubiKey, recovery], keys, person));
        vault.SaveLock(vault.Lock);

        var session = new VaultSession(vault, new OpenedLock(keys, yubiKey.Id, yubiKey.Firmware));
        session.Start(person);
        return new NewVault(vault, new OpenVault(session), code);
    }

    public async Task<OpenVault> UnlockAsync(IVaultOpener opener, CancellationToken cancellation)
    {
        var session = new VaultSession(this, await this.OpenLockAsync(opener, cancellation).ConfigureAwait(false));
        session.Start();
        return new OpenVault(session);
    }

    public bool HasDatabase(string id) => Directory.Exists(Path.Combine(this.Place.DatabasesFolder, SealedDatabase.RequireSafeName(id)));

    public void Dispose() => this.Device.Dispose();

    internal static Vault Join(VaultPlace place, LocalDevice device, VaultLock vaultLock)
    {
        var vault = new Vault(place, device, vaultLock);
        vault.SaveLock(vaultLock);
        return vault;
    }

    internal static void RequireEmpty(VaultPlace place)
    {
        if (File.Exists(place.LockPath))
        {
            throw new InvalidOperationException("There is already a vault in this folder.");
        }
    }

    internal IEnumerable<(string Name, byte[] Content)> ReadAllFiles() =>
        Directory.EnumerateDirectories(this.Place.DatabasesFolder)
            .SelectMany(folder => this.ReadFilesOf(Path.GetFileName(folder)))
            .Prepend(("vault.lock", File.ReadAllBytes(this.Place.LockPath)));

    internal IEnumerable<(string Name, byte[] Content)> ReadFilesOf(string database) => this.FilesOf(database).ReadAll()
        .Select(file => ($"databases/{database}/{file.Name}", file.Content));

    internal SealedDatabase FilesOf(string database)
    {
        lock (this.gate)
        {
            if (!this.files.TryGetValue(database, out var found))
            {
                this.files[database] = found = new SealedDatabase(this.Place.DatabasesFolder, database);
            }

            return found;
        }
    }

    // Also works for a database that is too damaged to be read.
    internal void DeleteFiles(string database)
    {
        lock (this.gate)
        {
            this.files.Remove(database, out var open);
            open?.Delete();
            var folder = Path.Combine(this.Place.DatabasesFolder, SealedDatabase.RequireSafeName(database));
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }

    internal void SaveLock(VaultLock vaultLock)
    {
        SafeFile.Replace(this.Place.LockPath, JsonSerializer.SerializeToUtf8Bytes(vaultLock, KeysJson.Default.VaultLock));
        this.Lock = vaultLock;
    }

    // Two devices may have changed the keys independently. Merging needs the vault key, so it waits for the next unlock.
    internal void ReceiveLock(VaultLock received)
    {
        if (received.Vault != this.Id
            || !received.IsSignedBy(this.Device.Identity.Person)
            || received.Version == this.Lock.Version
            || this.Lock.DescendsFrom(received))
        {
            return;
        }

        if (received.DescendsFrom(this.Lock))
        {
            this.SaveLock(received);
            return;
        }

        SafeFile.Replace(this.Place.PendingLockPath, JsonSerializer.SerializeToUtf8Bytes(received, KeysJson.Default.VaultLock));
    }

    internal bool MustObey(Farewell farewell) =>
        farewell.IsFor(this.Device.Identity.Certificate)
        && !this.Lock.Includes(farewell.Keys)
        && ReadLock(this.Place.PendingLockPath)?.Includes(farewell.Keys) != true;

    internal void Erase()
    {
        this.Device.Forget();
        try
        {
            DeleteFrom(this.Place);
        }
        catch (Exception exception) when ((exception is IOException or UnauthorizedAccessException) && !File.Exists(this.Place.LockPath))
        {
            // Somebody still reads a database. Without the keys it is worthless, and the app cleans up after closing the vault.
        }
    }

    internal void NoteErased() => this.Erased?.Invoke(this, EventArgs.Empty);

    internal async Task<OpenedLock> OpenLockAsync(IVaultOpener opener, CancellationToken cancellation)
    {
        if (!this.Lock.IsSignedBy(this.Device.Identity.Person))
        {
            throw new CryptographicException("The list of keys was changed from outside.");
        }

        using var slot = await opener.OpenSlotAsync(this.Lock, cancellation).ConfigureAwait(false);
        var pending = ReadLock(this.Place.PendingLockPath);
        pending = pending?.IsSignedBy(this.Device.Identity.Person) == true ? pending : null;
        if (pending?.RemovedSlots.Contains(slot.Id) == true)
        {
            throw new SecurityKeyException(SecurityKeyProblem.NotEnrolled);
        }

        var keys = slot.Open(this.Lock);
        if (pending?.Slots.Any(candidate => candidate.Id == slot.Id) != true)
        {
            return new OpenedLock(keys, slot.Id, slot.Firmware);
        }

        using var pendingKeys = slot.Open(pending);
        keys.Add(pendingKeys.Export());
        return new OpenedLock(keys, slot.Id, slot.Firmware, pending);
    }

    internal void MergeLock(VaultLock pending, KeyChain keys, PersonIdentity person)
    {
        this.SaveLock(this.Lock.MergeWith(pending, keys, person));
        File.Delete(this.Place.PendingLockPath);
    }

    internal IReadOnlyList<Invitation> Invitations() =>
        Directory.Exists(this.Place.InvitationsFolder)
            ? [.. Directory.EnumerateFiles(this.Place.InvitationsFolder, "*.json")
                .Select(path => JsonSerializer.Deserialize(File.ReadAllBytes(path), VaultJson.Default.Invitation)!)]
            : [];

    internal void SaveInvitation(Invitation invitation) =>
        SafeFile.Replace(
            this.InvitationPath(invitation.Database, invitation.Recipient),
            JsonSerializer.SerializeToUtf8Bytes(invitation, VaultJson.Default.Invitation));

    internal void DeleteInvitation(string database, string recipient) => File.Delete(this.InvitationPath(database, recipient));

    private static VaultLock? ReadLock(string path) =>
        File.Exists(path) ? JsonSerializer.Deserialize(File.ReadAllBytes(path), KeysJson.Default.VaultLock) : null;

    private string InvitationPath(string database, string recipient) =>
        Path.Combine(this.Place.InvitationsFolder, $"{SealedDatabase.RequireSafeName(database)}-{SealedDatabase.RequireSafeName(recipient)}.json");
}
