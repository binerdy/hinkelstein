using System.Text.Json.Serialization;

namespace Hinkelstein.Core.Syncing;

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseStringEnumConverter = true)]
[JsonSerializable(typeof(SyncGreeting))]
[JsonSerializable(typeof(SyncMessage))]
internal sealed partial class SyncJson : JsonSerializerContext;
