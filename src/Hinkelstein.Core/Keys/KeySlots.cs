using Hinkelstein.Core.Foundation.Cryptography;
using Hinkelstein.Core.Foundation.SecurityKeys;
using Hinkelstein.Core.Passwords;

namespace Hinkelstein.Core.Keys;

internal static class KeySlots
{
    // Deriving right after enrolling proves that the new key really opens the vault before anything depends on it.
    public static async Task<KeySlot> EnrollAsync(
        string name,
        ReadOnlyMemory<byte> salt,
        IReadOnlyList<ReadOnlyMemory<byte>> alreadyEnrolled,
        ISecurityKey securityKey,
        TimeProvider time,
        CancellationToken cancellation)
    {
        var credential = await securityKey.CreateCredentialAsync(name, alreadyEnrolled, cancellation).ConfigureAwait(false);
        using var answer = await securityKey.DeriveSecretAsync([credential], salt, cancellation).ConfigureAwait(false);
        using var slotKey = SlotKey.FromYubiKey(answer.Secret);
        return new KeySlot(Database.NewId(), name.Trim(), KeySlotKind.YubiKey, credential, slotKey.PublicKey, default, time.GetUtcNow(), answer.Firmware);
    }

    public static (KeySlot Slot, string Code) CreateRecoveryCode(TimeProvider time)
    {
        using var code = SecretBytes.Random(KeyDerivation.KeySize);
        using var slotKey = SlotKey.FromRecoveryCode(code);
        return (
            new KeySlot(Database.NewId(), string.Empty, KeySlotKind.RecoveryCode, default, slotKey.PublicKey, default, time.GetUtcNow()),
            SlotKey.Print(code));
    }
}
