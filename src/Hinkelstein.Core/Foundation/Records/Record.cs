namespace Hinkelstein.Core.Foundation.Records;

internal sealed class Record(string id, string kind)
{
    private readonly Dictionary<string, Field> fields = [];

    public string Id => id;

    public string Kind => kind;

    public Stamp CreatedAt { get; private set; } = new(long.MaxValue, string.Empty);

    public Stamp ChangedAt { get; private set; }

    public string Author { get; private set; } = string.Empty;

    public IReadOnlyDictionary<string, Field> Fields => this.fields;

    public string? this[string field] => this.fields.GetValueOrDefault(field)?.Current?.Value;

    public void Apply(Change change, string author)
    {
        if (change.Stamp < this.CreatedAt)
        {
            this.CreatedAt = change.Stamp;
            this.Author = author;
        }

        this.ChangedAt = change.Stamp > this.ChangedAt ? change.Stamp : this.ChangedAt;
        foreach (var (name, write) in change.Fields)
        {
            if (!this.fields.TryGetValue(name, out var field))
            {
                this.fields[name] = field = new Field();
            }

            field.Apply(change.Stamp, write, author);
        }
    }

    public void Withhold(Func<string, string, string?, string?> shorten)
    {
        foreach (var (name, field) in this.fields)
        {
            field.Withhold(value => shorten(kind, name, value));
        }
    }
}
