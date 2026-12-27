using System.Text.Json.Serialization;
using Hinkelstein.Core.Foundation.Identity;
using Hinkelstein.Core.Foundation.Records;

namespace Hinkelstein.Core.Foundation.Storage;

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(Change))]
[JsonSerializable(typeof(SealedChange))]
[JsonSerializable(typeof(LogHead))]
[JsonSerializable(typeof(Certificate))]
[JsonSerializable(typeof(Dictionary<string, byte[]>))]
internal sealed partial class CoreJson : JsonSerializerContext;
