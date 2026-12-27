using System.Text.Json.Serialization;

namespace Hinkelstein.Core.Devices;

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseStringEnumConverter = true)]
[JsonSerializable(typeof(LinkIntroduction))]
[JsonSerializable(typeof(LinkWelcome))]
internal sealed partial class DevicesJson : JsonSerializerContext;
