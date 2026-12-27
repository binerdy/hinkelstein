using Hinkelstein.Core.Keys;

namespace Hinkelstein.Core.Vaults;

public sealed class RecoveryCodeOpener(string recoveryCode) : IVaultOpener
{
    Task<OpenedSlot> IVaultOpener.OpenSlotAsync(VaultLock vaultLock, CancellationToken cancellation)
    {
        using var code = SlotKey.Parse(recoveryCode) ?? throw new WrongRecoveryCodeException();
        var slotKey = SlotKey.FromRecoveryCode(code);
        var slot = vaultLock.Slots.FirstOrDefault(slot =>
                slot.Kind == KeySlotKind.RecoveryCode && slot.PublicKey.Span.SequenceEqual(slotKey.PublicKey.Span))
            ?? throw new WrongRecoveryCodeException();
        return Task.FromResult(new OpenedSlot(slot.Id, slotKey));
    }
}
