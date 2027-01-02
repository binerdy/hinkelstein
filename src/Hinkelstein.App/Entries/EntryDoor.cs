using Hinkelstein.App.Foundation;
using Hinkelstein.App.Frame;
using Hinkelstein.Core.Passwords;

namespace Hinkelstein.App.Entries;

// One touch brings the secrets of one entry, and the history says so.
internal sealed class EntryDoor(Workspace workspace)
{
    // Null if the user changed their mind.
    public async Task<Entry?> OpenAsync(string databaseId, string id, UseKind use)
    {
        Entry? opened = null;
        var isDone = await workspace.ChangeAsync(vault =>
        {
            var database = vault.Databases.Find(databaseId);
            opened = database?.Find(id) ?? throw new InvalidOperationException(Texts.Get("entry.gone"));
            database.NoteUse(id, use);
        });
        return isDone ? opened : null;
    }
}
