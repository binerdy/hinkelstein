using Hinkelstein.Core.Foundation.Identity;

namespace Hinkelstein.Core.Vaults;

internal sealed record LocalDeviceState(ReadOnlyMemory<byte> Seed, Certificate Certificate, string Name, IReadOnlyList<Link> Links, IReadOnlyList<string> Declined);
