using System.Text.Json.Serialization;
using Hinkelstein.Core.Keys;

namespace Hinkelstein.Core.Backups;

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseStringEnumConverter = true)]
[JsonSerializable(typeof(ArchiveIndex))]
[JsonSerializable(typeof(IReadOnlyList<ExportedDatabase>))]
[JsonSerializable(typeof(VaultLock))]
internal sealed partial class BackupsJson : JsonSerializerContext;
