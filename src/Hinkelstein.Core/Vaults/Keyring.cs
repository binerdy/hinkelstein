using System.Text.Json;
using Hinkelstein.Core.Foundation.Cryptography;
using Hinkelstein.Core.Foundation.Identity;
using Hinkelstein.Core.Foundation.Records;
using Hinkelstein.Core.Foundation.Storage;

namespace Hinkelstein.Core.Vaults;

// The personal part of the vault: who I am, my database keys and my devices. It syncs only between my own devices.
internal sealed class Keyring(RecordDatabase records) : IDisposable
{
    private const string Me = "me";
    private const string KeyKind = "key";
    private const string DatabaseKind = "database";
    private const string DeviceKind = "device";

    public RecordDatabase Records => records;

    public string UserName
    {
        get => records.Book.Find(Me, Me)?["name"] ?? string.Empty;
        set => records.Write(Me, Me, ("name", value.Trim()));
    }

    public IEnumerable<KeyringDatabase> Databases =>
        records.Book.OfKind(DatabaseKind)
            .Where(record => record["removed"] is null)
            .Select(record => new KeyringDatabase(record.Id, record["owner"]!));

    public IEnumerable<string> RemovedDatabases =>
        records.Book.OfKind(DatabaseKind).Where(record => record["removed"] is not null).Select(record => record.Id);

    public IEnumerable<KeyringDevice> Devices => records.Book.OfKind(DeviceKind).Select(ToDevice);

    public void StorePerson(PersonIdentity person) =>
        records.Write(Me, Me, ("seed", Convert.ToBase64String(person.Seed)), ("name", string.Empty));

    public PersonIdentity LoadPerson() => new(SecretBytes.TakeOver(Convert.FromBase64String(records.Book.Find(Me, Me)!["seed"]!)));

    public void StoreDatabase(string database, string owner, KeyChain keys)
    {
        this.StoreKeys(database, keys.Export());
        records.Write(database, DatabaseKind, ("owner", owner), ("removed", null));
    }

    public void StoreKeys(string database, IReadOnlyDictionary<string, byte[]> keys)
    {
        foreach (var (id, key) in keys)
        {
            records.Write($"{database}/{id}", KeyKind, ("database", database), ("id", id), ("key", Convert.ToBase64String(key)));
        }
    }

    public bool HasKey(string database, string id) => records.Book.Find(KeyKind, $"{database}/{id}") is not null;

    public string? OwnerOf(string database) => records.Book.Find(DatabaseKind, database)?["owner"];

    public KeyChain LoadKeys(string database) =>
        KeyChain.From(records.Book.OfKind(KeyKind)
            .Where(record => record["database"] == database)
            .ToDictionary(record => record["id"]!, record => Convert.FromBase64String(record["key"]!)));

    public void RemoveDatabase(string database) => records.Write(database, DatabaseKind, ("removed", "yes"));

    public void StoreDevice(KeyringDevice device) =>
        records.Write(
            device.Certificate.Device,
            DeviceKind,
            ("certificate", JsonSerializer.Serialize(device.Certificate, CoreJson.Default.Certificate)),
            ("name", device.Name),
            ("personName", device.PersonName),
            ("databases", device.Databases is null ? null : string.Join(',', device.Databases)),
            ("removed", device.IsRemoved ? "yes" : null),
            ("farewell", device.Farewell is null ? null : JsonSerializer.Serialize(device.Farewell, VaultJson.Default.Farewell)));

    public void Rest() => records.Rest(WithoutSecrets);

    public void Dispose() => records.Dispose();

    private static string? WithoutSecrets(string kind, string field, string? value) => (kind, field) switch
    {
        (Me, "name") or (KeyKind, "database" or "id") or (DatabaseKind or DeviceKind, _) => value,
        _ => null,
    };

    private static KeyringDevice ToDevice(Record record) =>
        new(
            JsonSerializer.Deserialize(record["certificate"]!, CoreJson.Default.Certificate)!,
            record["name"] ?? string.Empty,
            record["personName"] ?? string.Empty,
            record["databases"]?.Split(',', StringSplitOptions.RemoveEmptyEntries),
            record["removed"] is not null,
            record["farewell"] is { } farewell ? JsonSerializer.Deserialize(farewell, VaultJson.Default.Farewell) : null);
}
