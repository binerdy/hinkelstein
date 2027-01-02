namespace Hinkelstein.Core.Foundation.Records;

internal sealed class RecordBook(IRights rights)
{
    private readonly Dictionary<RecordKey, Record> records = [];
    private readonly HashSet<RecordKey> purged = [];
    private readonly List<string> abandonedFiles = [];

    public Record? Find(string kind, string id) => this.records.GetValueOrDefault(new RecordKey(kind, id));

    public IEnumerable<Record> OfKind(string kind) => this.records.Values.Where(record => record.Kind == kind);

    public bool IsPurged(RecordKey key) => this.purged.Contains(key);

    public IReadOnlyList<string> TakeAbandonedFiles()
    {
        List<string> files = [.. this.abandonedFiles];
        this.abandonedFiles.Clear();
        return files;
    }

    // Gets the kind, the field and the value, and says what of it may stay in memory.
    public void Withhold(Func<string, string, string?, string?> shorten)
    {
        foreach (var record in this.records.Values)
        {
            record.Withhold(shorten);
        }
    }

    public void Apply(Change change, string author)
    {
        if (!rights.MayWrite(change, author))
        {
            return;
        }

        var key = change.Target;
        if (change.IsPurge)
        {
            this.purged.Add(key);
            if (this.records.Remove(key, out var record))
            {
                this.Abandon(record["file"]);
            }
        }
        else if (this.purged.Contains(key))
        {
            this.Abandon(change.Fields.GetValueOrDefault("file")?.Value);
        }
        else
        {
            if (!this.records.TryGetValue(key, out var known))
            {
                this.records[key] = known = new Record(key.Id, key.Kind);
            }

            known.Apply(change, author);
        }
    }

    private void Abandon(string? file)
    {
        if (file is not null)
        {
            this.abandonedFiles.Add(file);
        }
    }
}
