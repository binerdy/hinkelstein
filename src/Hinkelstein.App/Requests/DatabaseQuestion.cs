using Hinkelstein.App.Foundation;
using Hinkelstein.Core.Passwords;

namespace Hinkelstein.App.Requests;

internal static class DatabaseQuestion
{
    public static async Task<Database?> AskAsync(Dialogs dialogs, IReadOnlyList<Database> databases, CancellationToken cancellation)
    {
        if (databases is [var only])
        {
            return only;
        }

        var question = new Question
        {
            Title = Texts.Get("fill.database"),
            Choices = [.. databases.Select(database => new Choice(database.Name, string.Empty, database))],
            Accept = Texts.Get("save"),
        };
        return await dialogs.AskAsync(question, cancellation) ? (Database)question.Chosen!.Value : null;
    }
}
