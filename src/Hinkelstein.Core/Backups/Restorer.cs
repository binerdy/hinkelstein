using System.Security.Cryptography;
using System.Text.Json;
using Hinkelstein.Core.Foundation.Cryptography;
using Hinkelstein.Core.Foundation.Identity;
using Hinkelstein.Core.Foundation.Records;
using Hinkelstein.Core.Foundation.Storage;
using Hinkelstein.Core.Keys;
using Hinkelstein.Core.Passwords;
using Hinkelstein.Core.Vaults;

namespace Hinkelstein.Core.Backups;

public static class Restorer
{
    // Brings a lost vault back on a device without one. The device gets a new identity, as the old one may still be out there.
    public static async Task<Vault> RestoreAsync(
        Stream backup, VaultPlace place, string deviceName, IVaultOpener opener, CancellationToken cancellation)
    {
        Vault.RequireEmpty(place);
        var (vaultLock, files) = await Archive.ReadAsync(backup, cancellation).ConfigureAwait(false);
        if (files.ContainsKey(Archive.KeysName))
        {
            throw new BackupDamagedException("This is an export of single databases. Create a vault first, then import it.");
        }

        using var slot = await opener.OpenSlotAsync(vaultLock, cancellation).ConfigureAwait(false);
        var keys = slot.Open(vaultLock);
        WriteDatabases(files, place);
        try
        {
            using var person = LoadPerson(place, vaultLock, keys);
            if (!vaultLock.IsSignedBy(person.Id))
            {
                throw new BackupDamagedException("The list of keys does not belong to this backup.");
            }

            var seed = RandomNumberGenerator.GetBytes(KeyDerivation.KeySize);
            using var deviceKey = HybridSigningKey.FromSeed(seed);
            var device = LocalDevice.Create(place, seed, deviceName, person.Certify(deviceKey.PublicKey));
            return Vault.Join(place, device, vaultLock);
        }
        catch
        {
            Directory.Delete(place.DatabasesFolder, recursive: true);
            throw;
        }
    }

    // Adds the databases of an export or backup to the open vault.
    public static async Task<IReadOnlyList<Database>> ImportAsync(
        Stream backup, OpenVault vault, IVaultOpener opener, CancellationToken cancellation)
    {
        var (vaultLock, files) = await Archive.ReadAsync(backup, cancellation).ConfigureAwait(false);
        using var slot = await opener.OpenSlotAsync(vaultLock, cancellation).ConfigureAwait(false);
        using var keys = slot.Open(vaultLock);

        var temporary = vault.Session.Place with { Folder = Path.Combine(vault.Session.Place.Folder, "import") };
        try
        {
            WriteDatabases(files, temporary);
            var exported = files.TryGetValue(Archive.KeysName, out var sealedKeys)
                ? ReadKeys(sealedKeys, keys, vaultLock.Vault)
                : ReadKeysFromKeyring(temporary, vaultLock, keys);
            return [.. exported.Select(database => Import(database, temporary, vault, vaultLock.IsSignedBy(vault.Session.Person.Id)))];
        }
        finally
        {
            Directory.Delete(temporary.Folder, recursive: true);
        }
    }

    private static Database Import(ExportedDatabase exported, VaultPlace temporary, OpenVault vault, bool isFromMe)
    {
        var session = vault.Session;
        var source = new SealedDatabase(temporary.DatabasesFolder, exported.Id);
        var belongsHere = isFromMe && exported.Owner == (session.Keyring.OwnerOf(exported.Id) ?? session.Person.Id);
        if (!belongsHere)
        {
            using var foreign = new Database(source, KeyChain.From(exported.Keys), exported.Owner, session.Own);
            return Copy(foreign, vault);
        }

        if (session.DamagedDatabases.Contains(exported.Id))
        {
            session.Vault.DeleteFiles(exported.Id);
        }

        var target = session.Vault.FilesOf(exported.Id);
        foreach (var author in source.Lengths.Keys)
        {
            if (source.ChangesAfter(author, target.Lengths.GetValueOrDefault(author)) is var (head, changes))
            {
                target.TryAppend(head, changes);
            }
        }

        foreach (var file in source.Files.Where(target.Wants))
        {
            target.WriteFile(file, source.ReadFile(file));
        }

        using var chain = KeyChain.From(exported.Keys);
        session.Keyring.StoreDatabase(exported.Id, exported.Owner, chain);
        session.Device.WelcomeBack(exported.Id);
        vault.Refresh();
        return session.FindDatabase(exported.Id)!;
    }

    // Someone else signed that database, so its owner's rights cannot move here. Its content can.
    private static Database Copy(Database foreign, OpenVault vault)
    {
        var copy = vault.Databases.Create(foreign.Name);
        foreach (var entry in foreign.Entries)
        {
            var id = copy.Add(entry);
            foreach (var attachment in foreign.AttachmentsOf(entry.Id))
            {
                using var content = foreign.OpenAttachment(attachment.Id);
                if (content is not null)
                {
                    copy.Attach(id, attachment.Name, content.Span);
                }
            }
        }

        return copy;
    }

    private static IReadOnlyList<ExportedDatabase> ReadKeys(byte[] sealedKeys, KeyChain keys, string vault)
    {
        using var plaintext = SealedBox.Open(keys.Current.Span, sealedKeys, Exporter.ContextOf(vault));
        return JsonSerializer.Deserialize(plaintext.Span, BackupsJson.Default.IReadOnlyListExportedDatabase)!;
    }

    private static List<ExportedDatabase> ReadKeysFromKeyring(VaultPlace place, VaultLock vaultLock, KeyChain keys)
    {
        using var keyring = OpenKeyring(place, vaultLock, keys);
        return [.. keyring.Databases
            .Where(database => Directory.Exists(Path.Combine(place.DatabasesFolder, database.Id)))
            .Select(database => new ExportedDatabase(database.Id, database.Owner, keyring.LoadKeys(database.Id).Export()))];
    }

    private static PersonIdentity LoadPerson(VaultPlace place, VaultLock vaultLock, KeyChain keys)
    {
        using var keyring = OpenKeyring(place, vaultLock, keys);
        return keyring.LoadPerson();
    }

    private static Keyring OpenKeyring(VaultPlace place, VaultLock vaultLock, KeyChain keys)
    {
        // Reading needs no real identity; only writing does.
        using var nobody = new PersonIdentity(SecretBytes.Random(KeyDerivation.KeySize));
        var reader = new DeviceIdentity(nobody.Signing, nobody.Certify(nobody.Signing.PublicKey));
        var files = new SealedDatabase(place.DatabasesFolder, vaultLock.Vault);
        var owner = Fingerprint.Of(vaultLock.PersonKey.Span);
        return new Keyring(new RecordDatabase(files, keys, reader, new StampClock(place.Time, reader.Id), new SoleRights(owner)));
    }

    private static void WriteDatabases(IReadOnlyDictionary<string, byte[]> files, VaultPlace place)
    {
        foreach (var (name, content) in files.Where(file => file.Key.StartsWith("databases/", StringComparison.Ordinal)))
        {
            // Rebuilt from checked parts: an archive from outside must not choose where its files end up.
            var parts = name.Split('/').Skip(1).ToList();
            if (parts.Count is < 2 or > 3 || parts.Any(part => !SealedDatabase.IsSafeFileName(part)))
            {
                throw new BackupDamagedException($"{name} is not a file of a vault.");
            }

            SafeFile.Replace(Path.Combine([place.DatabasesFolder, .. parts]), content);
        }
    }
}
