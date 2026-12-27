using System.Text.Json.Serialization;
using Hinkelstein.Core.Foundation.Storage;

namespace Hinkelstein.Core.Syncing;

[JsonPolymorphic(TypeDiscriminatorPropertyName = "is")]
[JsonDerivedType(typeof(LogPart), "log")]
[JsonDerivedType(typeof(FilePart), "file")]
[JsonDerivedType(typeof(Finished), "finished")]
internal abstract record SyncMessage
{
    internal sealed record LogPart(string Database, LogHead Head, IReadOnlyList<SealedChange> Changes) : SyncMessage;

    internal sealed record FilePart(string Database, string Name, ReadOnlyMemory<byte> Content, bool IsLast) : SyncMessage;

    internal sealed record Finished : SyncMessage;
}
