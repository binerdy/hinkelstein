using Hinkelstein.Core.Foundation.Identity;

namespace Hinkelstein.Core.Vaults;

// No list of databases means all of them, including those created later.
internal sealed record KeyringDevice(
    Certificate Certificate, string Name, string PersonName, IReadOnlyList<string>? Databases, bool IsRemoved, Farewell? Farewell = null);
