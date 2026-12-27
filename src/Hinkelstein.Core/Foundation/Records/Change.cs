namespace Hinkelstein.Core.Foundation.Records;

internal sealed record Change(Stamp Stamp, string Record, string Kind, IReadOnlyDictionary<string, FieldWrite> Fields)
{
    public const string PurgeKind = "purge";

    public static Change Purge(Stamp stamp, string record) => new(stamp, record, PurgeKind, new Dictionary<string, FieldWrite>());
}
