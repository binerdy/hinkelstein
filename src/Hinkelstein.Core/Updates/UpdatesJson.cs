using System.Text.Json;
using System.Text.Json.Serialization;

namespace Hinkelstein.Core.Updates;

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, WriteIndented = true)]
[JsonSerializable(typeof(ReleaseManifest))]
internal sealed partial class UpdatesJson : JsonSerializerContext;
