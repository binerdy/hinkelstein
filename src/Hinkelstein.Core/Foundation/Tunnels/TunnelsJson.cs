using System.Text.Json.Serialization;

namespace Hinkelstein.Core.Foundation.Tunnels;

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower, RespectNullableAnnotations = true, RespectRequiredConstructorParameters = true)]
[JsonSerializable(typeof(GitHubRelease))]
[JsonSerializable(typeof(TunnelRelease))]
internal sealed partial class TunnelsJson : JsonSerializerContext;
