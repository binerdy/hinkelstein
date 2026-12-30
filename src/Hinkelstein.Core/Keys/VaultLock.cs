using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Hinkelstein.Core.Foundation.Cryptography;
using Hinkelstein.Core.Foundation.Identity;
using Hinkelstein.Core.Foundation.Records;
using Hinkelstein.Core.Foundation.Storage;

namespace Hinkelstein.Core.Keys;

// Anyone who has a copy knows the public keys of the slots and could seal keys of their own for them.
// So it counts only with the signature of the person, whose key lies inside the vault.
internal sealed record VaultLock(
    string Vault,
    ReadOnlyMemory<byte> Salt,
    IReadOnlyList<KeySlot> Slots,
    IReadOnlyList<string> RemovedSlots,
    IReadOnlyList<string> Ancestors,
    ReadOnlyMemory<byte> SealedKeys,
    ReadOnlyMemory<byte> PersonKey,
    ReadOnlyMemory<byte> Signature)
{
    private const int RememberedAncestors = 200;
    private const string Context = "vault lock";

    [JsonIgnore]
    public string Version => Fingerprint.Of(JsonSerializer.SerializeToUtf8Bytes(this, KeysJson.Default.VaultLock));

    [JsonIgnore]
    public IReadOnlyList<ReadOnlyMemory<byte>> Credentials =>
        [.. this.Slots.Where(slot => slot.Kind == KeySlotKind.YubiKey).Select(slot => slot.Credential)];

    public static VaultLock Create(string vault, ReadOnlyMemory<byte> salt, IReadOnlyList<KeySlot> slots, KeyChain keys, PersonIdentity person) =>
        Seal(vault, salt, slots, [], [], keys, person);

    public bool IsSignedBy(string person) =>
        Fingerprint.Of(this.PersonKey.Span) == person
        && HybridSigningKey.Verify(this.PersonKey.Span, Statement(this), this.Signature.Span, Context);

    public bool DescendsFrom(VaultLock other) => this.Ancestors.Contains(other.Version);

    public bool Includes(string version) => this.Version == version || this.Ancestors.Contains(version);

    public KeyChain Open(string slotId, HybridEncryptionKey slotKey)
    {
        var slot = this.Slots.First(candidate => candidate.Id == slotId);
        using var vaultKey = slotKey.Open(slot.SealedVaultKey.Span, SlotContext(this.Vault, slotId));
        using var exported = SealedBox.Open(vaultKey.Span, this.SealedKeys.Span, KeysContext(this.Vault));
        return KeyChain.From(JsonSerializer.Deserialize(exported.Span, CoreJson.Default.DictionaryStringByteArray)!);
    }

    public VaultLock Replace(IEnumerable<KeySlot> slots, KeyChain keys, PersonIdentity person) =>
        Seal(
            this.Vault,
            this.Salt,
            [.. slots],
            [.. this.RemovedSlots.Union(this.Slots.Select(slot => slot.Id).Except(slots.Select(slot => slot.Id)))],
            [.. this.Ancestors.Append(this.Version).TakeLast(RememberedAncestors)],
            keys,
            person);

    public VaultLock MergeWith(VaultLock other, KeyChain keys, PersonIdentity person)
    {
        var removed = this.RemovedSlots.Union(other.RemovedSlots).ToList();
        return Seal(
            this.Vault,
            this.Salt,
            [.. this.Slots.UnionBy(other.Slots, slot => slot.Id).Where(slot => !removed.Contains(slot.Id))],
            removed,
            [.. this.Ancestors.Union(other.Ancestors).Append(this.Version).Append(other.Version).TakeLast(RememberedAncestors)],
            keys,
            person);
    }

    private static VaultLock Seal(
        string vault,
        ReadOnlyMemory<byte> salt,
        IReadOnlyList<KeySlot> slots,
        IReadOnlyList<string> removed,
        IReadOnlyList<string> ancestors,
        KeyChain keys,
        PersonIdentity person)
    {
        using var vaultKey = SecretBytes.Random(KeyDerivation.KeySize);
        var exported = JsonSerializer.SerializeToUtf8Bytes(keys.Export(), CoreJson.Default.DictionaryStringByteArray);
        var draft = new VaultLock(
            vault,
            salt,
            [.. slots.Select(slot => slot with { SealedVaultKey = HybridEncryptionKey.Seal(slot.PublicKey.Span, vaultKey.Span, SlotContext(vault, slot.Id)) })],
            removed,
            ancestors,
            SealedBox.Seal(vaultKey.Span, exported, KeysContext(vault)),
            person.Signing.PublicKey,
            default);
        CryptographicOperations.ZeroMemory(exported);
        return draft with { Signature = person.Signing.Sign(Statement(draft), Context) };
    }

    private static byte[] Statement(VaultLock content) =>
        JsonSerializer.SerializeToUtf8Bytes(content with { Signature = default }, KeysJson.Default.VaultLock);

    private static string SlotContext(string vault, string slot) => $"slot|{vault}|{slot}";

    private static string KeysContext(string vault) => $"keys|{vault}";
}
