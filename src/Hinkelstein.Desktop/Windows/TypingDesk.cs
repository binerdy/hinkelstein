using Avalonia.Threading;
using Hinkelstein.App.Foundation;
using Hinkelstein.App.Frame;
using Hinkelstein.Core.Filling;
using Hinkelstein.Core.Passwords;

namespace Hinkelstein.Desktop.Windows;

// Types a login into desktop programs, which cannot tell us who they are. For websites the browser extension checks the address.
internal sealed class TypingDesk : IDisposable
{
    private readonly Workspace workspace;
    private readonly HotKey hotKey;

    public TypingDesk(Workspace workspace)
    {
        this.workspace = workspace;
        this.hotKey = new HotKey(() =>
        {
            var target = TargetWindow.InFront();
            Dispatcher.UIThread.Post(() => _ = this.TypeAsync(target));
        });
    }

    public void Dispose() => this.hotKey.Dispose();

    private static async Task<FoundLogin?> ChooseAsync(Workspace workspace, IReadOnlyList<FoundLogin> logins, CancellationToken cancellation)
    {
        var question = new Question
        {
            Title = Texts.Get("request.choose"),
            InputLabel = Texts.Get("search"),
            Choices = [.. logins.Select(login => new Choice(login.Entry.Title, $"{login.Database.Name} · {login.Entry.UserName}", login))],
            Accept = Texts.Get("typing.title"),
        };
        return await workspace.Dialogs.AskAsync(question, cancellation) ? (FoundLogin)question.Chosen!.Value : null;
    }

    private async Task TypeAsync(TargetWindow? target)
    {
        if (target is null or { IsOurs: true } || this.workspace.Door is not { } door)
        {
            return;
        }

        this.workspace.Platform.BringToFront();
        if (target.IsBrowser)
        {
            this.workspace.Activity.Warn(Texts.Get("typing.browser"));
            return;
        }

        var question = new Question { Title = Texts.Get("typing.title"), Message = Texts.Format("typing.help", target.Title), Accept = Texts.Get("next") };
        if (!await this.workspace.AskAsync(question))
        {
            return;
        }

        await this.workspace.Activity.TouchAsync(cancellation => door.UseOnceAsync(
            async vault =>
            {
                if (await ChooseAsync(this.workspace, LoginFinder.All(vault), cancellation) is not { } login)
                {
                    return false;
                }

                login.Database.NoteUse(login.Entry.Id, UseKind.Filled);
                var isTyped = await target.TypeAsync(login.Entry.UserName, login.Entry.Password);
                if (!isTyped)
                {
                    this.workspace.Activity.Warn(Texts.Get("typing.moved"));
                }

                return isTyped;
            },
            cancellation));
        this.workspace.Sync?.NoteChange();
    }
}
