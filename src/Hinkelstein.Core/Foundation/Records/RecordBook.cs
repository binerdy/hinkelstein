namespace Hinkelstein.Core.Foundation.Records;

internal sealed class RecordBook(Func<Change, string, bool> isAllowed)
{
    private readonly Dictionary<string, Record> records = [];
    private readonly HashSet<string> purged = [];

    public Record? Find(string id) => this.records.GetValueOrDefault(id);

    public IEnumerable<Record> OfKind(string kind) => this.records.Values.Where(record => record.Kind == kind);

    public bool IsPurged(string id) => this.purged.Contains(id);

    public void Apply(Change change, string author)
    {
        if (!isAllowed(change, author))
        {
            return;
        }

        if (change.Kind == Change.PurgeKind)
        {
            this.purged.Add(change.Record);
            this.records.Remove(change.Record);
            return;
        }

        if (this.purged.Contains(change.Record))
        {
            return;
        }

        if (!this.records.TryGetValue(change.Record, out var record))
        {
            this.records[change.Record] = record = new Record(change.Record, change.Kind);
        }

        if (record.Kind == change.Kind)
        {
            record.Apply(change, author);
        }
    }
}
