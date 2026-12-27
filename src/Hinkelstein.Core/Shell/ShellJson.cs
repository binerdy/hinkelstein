using System.Text.Json;
using System.Text.Json.Serialization;

namespace Hinkelstein.Core.Shell;

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, UseStringEnumConverter = true)]
[JsonSerializable(typeof(ShellRequest))]
[JsonSerializable(typeof(ShellAnswer))]
internal sealed partial class ShellJson : JsonSerializerContext;
