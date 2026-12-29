using System.Text.Json.Serialization;

namespace Hinkelstein.Core.Passkeys;

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(CreationWish))]
[JsonSerializable(typeof(SignInWish))]
[JsonSerializable(typeof(ClientData))]
[JsonSerializable(typeof(PasskeyAnswer))]
internal sealed partial class PasskeysJson : JsonSerializerContext;
