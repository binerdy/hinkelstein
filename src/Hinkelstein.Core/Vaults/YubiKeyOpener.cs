using Hinkelstein.Core.Foundation.SecurityKeys;
using Hinkelstein.Core.Keys;

namespace Hinkelstein.Core.Vaults;

public sealed class YubiKeyOpener(ISecurityKey securityKey) : IVaultOpener
{
    async Task<OpenedSlot> IVaultOpener.OpenSlotAsync(VaultLock vaultLock, CancellationToken cancellation)
    {
        using var answer = await securityKey.DeriveSecretAsync(vaultLock.Credentials, vaultLock.Salt, cancellation).ConfigureAwait(false);
        var slot = vaultLock.Slots.FirstOrDefault(slot => slot.Credential.Span.SequenceEqual(answer.Credential.Span))
            ?? throw new SecurityKeyException(SecurityKeyProblem.NotEnrolled);
        return new OpenedSlot(slot.Id, SlotKey.FromYubiKey(answer.Secret), answer.Firmware);
    }
}
