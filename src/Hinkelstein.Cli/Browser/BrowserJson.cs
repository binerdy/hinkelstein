using System.Text.Json;
using System.Text.Json.Serialization;

namespace Hinkelstein.Cli.Browser;

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(BrowserMessage))]
[JsonSerializable(typeof(BrowserAnswer))]
[JsonSerializable(typeof(HostManifest))]
internal sealed partial class BrowserJson : JsonSerializerContext;
