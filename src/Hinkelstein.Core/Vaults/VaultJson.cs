using System.Text.Json.Serialization;
using Hinkelstein.Core.Sharing;

namespace Hinkelstein.Core.Vaults;

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(LocalDeviceState))]
[JsonSerializable(typeof(Invitation))]
[JsonSerializable(typeof(Farewell))]
internal sealed partial class VaultJson : JsonSerializerContext;
