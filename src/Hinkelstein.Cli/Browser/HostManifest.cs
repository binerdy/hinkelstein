using System.Text.Json.Serialization;

namespace Hinkelstein.Cli.Browser;

internal sealed record HostManifest(
    string Name,
    string Description,
    string Path,
    string Type,
    [property: JsonPropertyName("allowed_origins")] IReadOnlyList<string>? AllowedOrigins,
    [property: JsonPropertyName("allowed_extensions")] IReadOnlyList<string>? AllowedExtensions);
