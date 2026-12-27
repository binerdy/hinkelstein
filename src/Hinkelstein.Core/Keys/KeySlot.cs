namespace Hinkelstein.Core.Keys;

// The public key lets us replace the vault key for every slot without having each YubiKey at hand.
public sealed record KeySlot(
    string Id,
    string Name,
    KeySlotKind Kind,
    ReadOnlyMemory<byte> Credential,
    ReadOnlyMemory<byte> PublicKey,
    ReadOnlyMemory<byte> SealedVaultKey,
    DateTimeOffset AddedAt,
    string? Firmware = null);
