using Hinkelstein.App.Foundation;
using Hinkelstein.Core.Keys;

namespace Hinkelstein.App.SecurityKeys;

public sealed record SecurityKeyRow(KeySlot Slot, bool CanRemove)
{
    public string Name => this.Slot.Name;

    public string Added => Texts.Format("keys.since", Texts.Date(this.Slot.AddedAt));
}
