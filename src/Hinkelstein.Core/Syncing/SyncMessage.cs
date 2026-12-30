using System.Text.Json.Serialization;
using Hinkelstein.Core.Foundation.Storage;

namespace Hinkelstein.Core.Syncing;

[JsonPolymorphic(TypeDiscriminatorPropertyName = "is")]
[JsonDerivedType(typeof(LogPart), "log")]
[JsonDerivedType(typeof(MissingBodies), "bodies")]
[JsonDerivedType(typeof(FilePart), "file")]
[JsonDerivedType(typeof(Finished), "finished")]
[JsonDerivedType(typeof(Erased), "erased")]
internal abstract record SyncMessage
{
    internal sealed record LogPart(string Database, LogHead Head, IReadOnlyList<SealedChange> Changes) : SyncMessage;

    internal sealed record MissingBodies(string Database, string Device, IReadOnlyDictionary<int, ReadOnlyMemory<byte>> Bodies) : SyncMessage;

    internal sealed record FilePart(string Database, string Name, ReadOnlyMemory<byte> Content, bool IsLast) : SyncMessage;

    internal sealed record Finished : SyncMessage;

    internal sealed record Erased : SyncMessage;
}
