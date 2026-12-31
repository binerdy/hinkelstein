using Hinkelstein.Core.Passwords;

namespace Hinkelstein.Core.Importing;

public sealed record ImportedEntry(EntryDraft Draft)
{
    public IReadOnlyList<ImportedFile> Files { get; init; } = [];

    // What the old password manager kept in this entry and Hinkelstein cannot.
    public IReadOnlyList<SkipReason> LeftOut { get; init; } = [];

    public void AddTo(Database database)
    {
        var id = database.Add(this.Draft);
        foreach (var file in this.Files)
        {
            database.Attach(id, file.Name, file.Content.Span);
        }
    }
}
