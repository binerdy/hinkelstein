namespace Hinkelstein.Core.Importing;

// Skipped tells the user what to look after before deleting the old password manager.
public sealed record ImportResult(IReadOnlyList<ImportedEntry> Entries, IReadOnlyList<SkippedItem> Skipped)
{
    public void AddTo(Passwords.Database database)
    {
        foreach (var entry in this.Entries)
        {
            var id = database.Add(entry.Draft);
            foreach (var file in entry.Files)
            {
                database.Attach(id, file.Name, file.Content.Span);
            }
        }
    }
}
