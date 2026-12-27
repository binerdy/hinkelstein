using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Hinkelstein.Core.Foundation.Cryptography;
using Hinkelstein.Core.Foundation.Records;
using Hinkelstein.Core.Foundation.Storage;

namespace Hinkelstein.Core.Keys;

internal sealed record VaultLock(
    string Vault,
    ReadOnlyMemory<byte> Salt,
    IReadOnlyList<KeySlot> Slots,
    IReadOnlyList<string> RemovedSlots,
    IReadOnlyList<string> Ancestors,
    ReadOnlyMemory<byte> SealedKeys,
    ReadOnlyMemory<byte> Proof)
{
    private const int RememberedAncestors = 200;

    [JsonIgnore]
    public string Version => Fingerprint.Of(JsonSerializer.SerializeToUtf8Bytes(this, KeysJson.Default.VaultLock));

    [JsonIgnore]
    public IReadOnlyList<ReadOnlyMemory<byte>> Credentials =>
        [.. this.Slots.Where(slot => slot.Kind == KeySlotKind.YubiKey).Select(slot => slot.Credential)];

    public static VaultLock Create(string vault, ReadOnlyMemory<byte> salt, IReadOnlyList<KeySlot> slots, KeyChain keys) =>
        Seal(vault, salt, slots, [], [], keys);

    public bool DescendsFrom(VaultLock other) => this.Ancestors.Contains(other.Version);

    public KeyChain Open(string slotId, HybridEncryptionKey slotKey)
    {
        var slot = this.Slots.First(candidate => candidate.Id == slotId);
        using var vaultKey = slotKey.Open(slot.SealedVaultKey.Span, SlotContext(this.Vault, slotId));

        // Without this check, someone could slip in a slot of their own and receive the next vault key.
        if (!CryptographicOperations.FixedTimeEquals(ProofOf(vaultKey, this), this.Proof.Span))
        {
            throw new CryptographicException("The list of keys was changed from outside.");
        }

        using var exported = SealedBox.Open(vaultKey.Span, this.SealedKeys.Span, KeysContext(this.Vault));
        return KeyChain.From(JsonSerializer.Deserialize(exported.Span, CoreJson.Default.DictionaryStringByteArray)!);
    }

    public VaultLock Replace(IEnumerable<KeySlot> slots, KeyChain keys) =>
        Seal(
            this.Vault,
            this.Salt,
            [.. slots],
            [.. this.RemovedSlots.Union(this.Slots.Select(slot => slot.Id).Except(slots.Select(slot => slot.Id)))],
            [.. this.Ancestors.Append(this.Version).TakeLast(RememberedAncestors)],
            keys);

    public VaultLock MergeWith(VaultLock other, KeyChain keys)
    {
        var removed = this.RemovedSlots.Union(other.RemovedSlots).ToList();
        return Seal(
            this.Vault,
            this.Salt,
            [.. this.Slots.UnionBy(other.Slots, slot => slot.Id).Where(slot => !removed.Contains(slot.Id))],
            removed,
            [.. this.Ancestors.Union(other.Ancestors).Append(this.Version).Append(other.Version).TakeLast(RememberedAncestors)],
            keys);
    }

    private static VaultLock Seal(
        string vault,
        ReadOnlyMemory<byte> salt,
        IReadOnlyList<KeySlot> slots,
        IReadOnlyList<string> removed,
        IReadOnlyList<string> ancestors,
        KeyChain keys)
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
            default);
        CryptographicOperations.ZeroMemory(exported);
        return draft with { Proof = ProofOf(vaultKey, draft) };
    }

    private static byte[] ProofOf(SecretBytes vaultKey, VaultLock content)
    {
        using var key = KeyDerivation.Derive(vaultKey.Span, "hinkelstein/vault-lock/proof/v1");
        return HMACSHA256.HashData(
            key.Span, JsonSerializer.SerializeToUtf8Bytes(content with { Proof = default }, KeysJson.Default.VaultLock));
    }

    private static string SlotContext(string vault, string slot) => $"slot|{vault}|{slot}";

    private static string KeysContext(string vault) => $"keys|{vault}";
}
