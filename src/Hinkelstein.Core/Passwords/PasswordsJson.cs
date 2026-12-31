using System.Text.Json.Serialization;

namespace Hinkelstein.Core.Passwords;

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(Passkey))]
internal sealed partial class PasswordsJson : JsonSerializerContext;
