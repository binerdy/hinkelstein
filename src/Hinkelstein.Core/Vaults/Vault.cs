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

    public string Id => this.Lock.Vault;

    public string DeviceId => this.Device.Identity.Id;

    public string DeviceName => this.Device.Name;

    public IReadOnlyList<Link> Links => this.Device.Links;

    internal VaultPlace Place { get; }

    internal LocalDevice Device { get; }

    internal VaultLock Lock { get; private set; }

    internal SealedDatabase KeyringFiles => this.FilesOf(this.Id);

    public static bool ExistsIn(VaultPlace place) => File.Exists(place.LockPath) && File.Exists(place.DevicePath);

    public static Vault Load(VaultPlace place) => new(place, LocalDevice.Load(place), ReadLock(place.LockPath)!);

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
        var vault = new Vault(place, device, VaultLock.Create(Passwords.Database.NewId(), salt, [yubiKey, recovery], keys));
        vault.SaveLock(vault.Lock);

        var session = new VaultSession(vault, keys);
        session.Start(person);
        return new NewVault(vault, new OpenVault(session), code);
    }

    public async Task<OpenVault> UnlockAsync(ISecurityKey securityKey, CancellationToken cancellation) =>
        this.Open(await this.OpenLockAsync(securityKey, cancellation).ConfigureAwait(false));

    public OpenVault Unlock(string recoveryCode)
    {
        using var code = SlotKey.Parse(recoveryCode) ?? throw new WrongRecoveryCodeException();
        using var slotKey = SlotKey.FromRecoveryCode(code);
        var slot = this.Lock.Slots.FirstOrDefault(slot =>
            slot.Kind == KeySlotKind.RecoveryCode && slot.PublicKey.Span.SequenceEqual(slotKey.PublicKey.Span));
        return slot is null ? throw new WrongRecoveryCodeException() : this.Open(this.OpenLock(slot.Id, slotKey));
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

    internal void DeleteFiles(string database)
    {
        this.FilesOf(database).Delete();
        lock (this.gate)
        {
            this.files.Remove(database);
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
        if (received.Vault != this.Id || received.Version == this.Lock.Version || this.Lock.DescendsFrom(received))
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

    internal async Task<KeyChain> OpenLockAsync(ISecurityKey securityKey, CancellationToken cancellation)
    {
        using var answer = await securityKey.DeriveSecretAsync(this.Lock.Credentials, this.Lock.Salt, cancellation).ConfigureAwait(false);
        using var slotKey = SlotKey.FromYubiKey(answer.Secret);
        var slot = this.Lock.Slots.FirstOrDefault(slot => slot.Credential.Span.SequenceEqual(answer.Credential.Span))
            ?? throw new SecurityKeyException(SecurityKeyProblem.NotEnrolled);
        return this.OpenLock(slot.Id, slotKey);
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

    private OpenVault Open(KeyChain keys)
    {
        var session = new VaultSession(this, keys);
        session.Start();
        return new OpenVault(session);
    }

    private KeyChain OpenLock(string slot, HybridEncryptionKey slotKey)
    {
        var keys = this.Lock.Open(slot, slotKey);
        if (ReadLock(this.Place.PendingLockPath) is { } pending)
        {
            if (pending.RemovedSlots.Contains(slot))
            {
                keys.Dispose();
                throw new SecurityKeyException(SecurityKeyProblem.NotEnrolled);
            }

            if (pending.Slots.Any(candidate => candidate.Id == slot))
            {
                using var pendingKeys = pending.Open(slot, slotKey);
                keys.Add(pendingKeys.Export());
                this.SaveLock(this.Lock.MergeWith(pending, keys));
                File.Delete(this.Place.PendingLockPath);
            }
        }

        return keys;
    }
}
