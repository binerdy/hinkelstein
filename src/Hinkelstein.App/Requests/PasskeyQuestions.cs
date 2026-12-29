using Hinkelstein.App.Foundation;
using Hinkelstein.Core.Filling;
using Hinkelstein.Core.Passkeys;
using Hinkelstein.Core.Passwords;

namespace Hinkelstein.App.Requests;

internal sealed class PasskeyQuestions(Dialogs dialogs, CancellationToken cancellation) : IPasskeyQuestions
{
    public Task<FoundLogin?> ChooseLoginAsync(IReadOnlyList<FoundLogin> logins) =>
        LoginQuestion.AskAsync(dialogs, logins, string.Empty, Texts.Get("allow"), cancellation);

    public Task<Database?> ChooseDatabaseAsync(IReadOnlyList<Database> databases) => DatabaseQuestion.AskAsync(dialogs, databases, cancellation);
}
