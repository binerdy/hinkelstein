using Hinkelstein.Core.Foundation.SecurityKeys;
using Hinkelstein.Core.Vaults;

namespace Hinkelstein.Core.Keys;

public sealed class KeyManager
{
    private const int SafeNumberOfKeys = 2;

    private readonly VaultSession session;

    internal KeyManager(VaultSession session) => this.session = session;

    public IReadOnlyList<KeySlot> YubiKeys => this.SlotsOf(KeySlotKind.YubiKey);

    public bool HasRecoveryCode => this.SlotsOf(KeySlotKind.RecoveryCode).Count > 0;

    public bool HasTooFewKeys => this.YubiKeys.Count < SafeNumberOfKeys;

    private IReadOnlyList<KeySlot> Slots => this.session.Vault.Lock.Slots;

    public async Task AddAsync(string name, ISecurityKey newKey, Confirmation confirmation, CancellationToken cancellation)
    {
        confirmation.Use();
        var slot = await this.EnrollAsync(name, newKey, this.session.Vault.Lock.Credentials, cancellation).ConfigureAwait(false);
        this.session.ReplaceLock(this.Slots.Append(slot));
    }

    // The old secret stays valid until the new one has proven that it works.
    public async Task RotateAsync(string slotId, ISecurityKey securityKey, Confirmation confirmation, CancellationToken cancellation)
    {
        confirmation.Use();
        var old = this.Slots.First(slot => slot.Id == slotId);
        var slot = await this.EnrollAsync(old.Name, securityKey, [], cancellation).ConfigureAwait(false);
        this.session.ReplaceLock(this.Slots.Where(other => other.Id != slotId).Append(slot));
    }

    public void Rename(string slotId, string name) =>
        this.session.ReplaceLock(this.Slots.Select(slot => slot.Id == slotId ? slot with { Name = name.Trim() } : slot));

    // Keys added where their version could not be read get it as soon as they are used elsewhere.
    public void NoteFirmware()
    {
        var (slotId, firmware) = (this.session.OpenedBy.Slot, this.session.OpenedBy.Firmware);
        if (firmware is not null && this.YubiKeys.Any(slot => slot.Id == slotId && slot.Firmware is null))
        {
            this.session.ReplaceLock(this.Slots.Select(slot => slot.Id == slotId ? slot with { Firmware = firmware } : slot));
        }
    }

    // Whoever holds the removed key may also hold an old copy of the vault, so everything written from now on uses new keys.
    public void Remove(string slotId, Confirmation confirmation)
    {
        if (this.YubiKeys.All(slot => slot.Id == slotId))
        {
            throw new InvalidOperationException("The last YubiKey cannot be removed.");
        }

        confirmation.Use();
        this.session.ReplaceLock(this.Slots.Where(slot => slot.Id != slotId), withNewKey: true);
        foreach (var database in this.session.Databases.Where(database => database.IsMine))
        {
            this.session.RotateKeys(database);
        }
    }

    public string ReplaceRecoveryCode(Confirmation confirmation)
    {
        confirmation.Use();
        var (slot, code) = KeySlots.CreateRecoveryCode(this.session.Place.Time);
        this.session.ReplaceLock(this.YubiKeys.Append(slot));
        return code;
    }

    private Task<KeySlot> EnrollAsync(
        string name, ISecurityKey securityKey, IReadOnlyList<ReadOnlyMemory<byte>> alreadyEnrolled, CancellationToken cancellation) =>
        KeySlots.EnrollAsync(name, this.session.Vault.Lock.Salt, alreadyEnrolled, securityKey, this.session.Place.Time, cancellation);

    private List<KeySlot> SlotsOf(KeySlotKind kind) => [.. this.Slots.Where(slot => slot.Kind == kind)];
}
