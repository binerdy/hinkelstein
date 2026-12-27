using Hinkelstein.App.Foundation;
using Hinkelstein.Core.Filling;

namespace Hinkelstein.App.Requests;

public static class LoginQuestion
{
    private const int FewEnoughToSee = 5;

    public static async Task<FoundLogin?> AskAsync(Dialogs dialogs, IReadOnlyList<FoundLogin> logins, string message, string accept, CancellationToken cancellation)
    {
        var question = new Question
        {
            Title = Texts.Get("request.choose"),
            Message = message,
            InputLabel = logins.Count > FewEnoughToSee ? Texts.Get("search") : string.Empty,
            Choices = [.. logins.Select(login => new Choice(login.Entry.Title, $"{login.Database.Name} · {login.Entry.UserName}", login))],
            Accept = accept,
        };
        return await dialogs.AskAsync(question, cancellation) ? (FoundLogin)question.Chosen!.Value : null;
    }
}
