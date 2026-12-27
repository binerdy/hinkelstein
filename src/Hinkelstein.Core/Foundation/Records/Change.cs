using System.Text.Json.Serialization;

namespace Hinkelstein.Core.Foundation.Records;

internal sealed record Change(Stamp Stamp, string Record, string Kind, IReadOnlyDictionary<string, FieldWrite> Fields)
{
    private const string PurgePrefix = "purge/";

    [JsonIgnore]
    public bool IsPurge => this.Kind.StartsWith(PurgePrefix, StringComparison.Ordinal);

    [JsonIgnore]
    public RecordKey Target => new(this.IsPurge ? this.Kind[PurgePrefix.Length..] : this.Kind, this.Record);

    // Changes come from other people's devices, and JSON may leave out anything.
    [JsonIgnore]
    public bool IsWellFormed =>
        this.Record is not null
        && this.Kind is not null
        && this.Stamp.IsReal
        && this.Fields?.Values.All(write => write?.Replaces is not null) == true;

    public static Change Purge(Stamp stamp, RecordKey target) =>
        new(stamp, target.Id, PurgePrefix + target.Kind, new Dictionary<string, FieldWrite>());
}
