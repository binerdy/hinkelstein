using System.Text.Json.Serialization;
using Hinkelstein.Core.Foundation.Identity;

namespace Hinkelstein.Core.Vaults;

// BeaconKey lets linked devices recognise each other on a network without telling anyone else who they are.
public sealed record Link(
    Certificate Certificate,
    string DeviceName,
    string PersonName,
    ReadOnlyMemory<byte> BeaconKey,
    IReadOnlyList<string> Databases,
    string Address = "",
    string AppVersion = "",
    DateTimeOffset? LastSeen = null)
{
    [JsonIgnore]
    public string Device => this.Certificate.Device;

    [JsonIgnore]
    public string Person => this.Certificate.Person;
}
