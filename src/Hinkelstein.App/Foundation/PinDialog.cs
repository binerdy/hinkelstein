using Avalonia.Threading;
using Hinkelstein.Core.Foundation.SecurityKeys.Ctap;

namespace Hinkelstein.App.Foundation;

public sealed class PinDialog(Dialogs dialogs) : IPinPrompt
{
    public Task<string?> AskAsync(int? attemptsLeft, CancellationToken cancellation) => Dispatcher.UIThread.InvokeAsync(async () =>
    {
        var question = new Question
        {
            Title = Texts.Get("pin.title"),
            Message = attemptsLeft is null ? string.Empty : Texts.Format("pin.attempts", attemptsLeft),
            InputLabel = Texts.Get("pin.label"),
            IsSecret = true,
        };
        return await dialogs.AskAsync(question, cancellation) ? question.Input : null;
    });
}
