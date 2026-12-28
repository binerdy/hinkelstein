using System.Text.Json;
using System.Text.Json.Serialization;

namespace Hinkelstein.Core.Shell.Signing;

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, UseStringEnumConverter = true)]
[JsonSerializable(typeof(SigningGreeting))]
[JsonSerializable(typeof(SigningOffer))]
[JsonSerializable(typeof(SignatureRequest))]
[JsonSerializable(typeof(SignatureAnswer))]
internal sealed partial class SigningJson : JsonSerializerContext;
