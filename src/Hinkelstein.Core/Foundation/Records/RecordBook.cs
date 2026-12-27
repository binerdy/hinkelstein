namespace Hinkelstein.Core.Foundation.Records;

internal sealed class RecordBook(Func<Change, string, bool> isAllowed)
{
    private readonly Dictionary<string, Record> records = [];
    private readonly HashSet<string> purged = [];
    private readonly List<string> abandonedFiles = [];

    public Record? Find(string id) => this.records.GetValueOrDefault(id);

    public IEnumerable<Record> OfKind(string kind) => this.records.Values.Where(record => record.Kind == kind);

    public bool IsPurged(string id) => this.purged.Contains(id);

    public IReadOnlyList<string> TakeAbandonedFiles()
    {
        List<string> files = [.. this.abandonedFiles];
        this.abandonedFiles.Clear();
        return files;
    }

    public void Apply(Change change, string author)
    {
        if (!isAllowed(change, author))
        {
            return;
        }

        if (change.Kind == Change.PurgeKind)
        {
            this.purged.Add(change.Record);
            if (this.records.Remove(change.Record, out var record) && record["file"] is { } file)
            {
                this.abandonedFiles.Add(file);
            }

            return;
        }

        if (this.purged.Contains(change.Record))
        {
            if (change.Fields.GetValueOrDefault("file")?.Value is { } file)
            {
                this.abandonedFiles.Add(file);
            }

            return;
        }

        if (!this.records.TryGetValue(change.Record, out var known))
        {
            this.records[change.Record] = known = new Record(change.Record, change.Kind);
        }

        if (known.Kind == change.Kind)
        {
            known.Apply(change, author);
        }
    }
}
