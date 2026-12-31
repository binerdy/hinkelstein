namespace Hinkelstein.Core.Importing;

// Reading waits until the user has chosen, because it may ask for a passphrase or a touch each time.
// It gives null for what is encrypted for somebody else.
public sealed record ImportCandidate(string Title, string Group, string UserName, Func<CancellationToken, Task<ImportedEntry?>> ReadAsync)
{
    public static ImportCandidate From(ImportedEntry entry) =>
        new(entry.Draft.Title, entry.Draft.Group, entry.Draft.UserName, _ => Task.FromResult<ImportedEntry?>(entry));
}
