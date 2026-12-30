using Hinkelstein.Core.Foundation.Identity;

namespace Hinkelstein.Core.Vaults;

// Owners says whom each database belongs to, so nobody can invite us to someone else's while the vault is locked.
internal sealed record LocalDeviceState(
    ReadOnlyMemory<byte> Seed,
    Certificate Certificate,
    string Name,
    IReadOnlyList<Link> Links,
    IReadOnlyList<string> Declined,
    IReadOnlyDictionary<string, string> Owners,
    IReadOnlyList<DismissedDevice>? Dismissed = null);
