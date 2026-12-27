using System.Text.Json.Serialization;

namespace Hinkelstein.Core.Keys;

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseStringEnumConverter = true)]
[JsonSerializable(typeof(VaultLock))]
internal sealed partial class KeysJson : JsonSerializerContext;
