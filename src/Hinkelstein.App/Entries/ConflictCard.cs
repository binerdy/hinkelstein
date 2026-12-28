namespace Hinkelstein.App.Entries;

// One entry with all versions to choose from. The title stays empty where the entry is known anyway.
public sealed record ConflictCard(string Title, string DatabaseId, string EntryId, IReadOnlyList<ConflictRow> Rows)
{
    public bool HasTitle => this.Title.Length > 0;
}
