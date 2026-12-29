using Avalonia.Threading;
using Hinkelstein.App.Foundation;
using Hinkelstein.App.Frame;
using Hinkelstein.App.Requests;
using Hinkelstein.Core.Filling;
using Hinkelstein.Core.Passwords;

namespace Hinkelstein.Desktop.Typing;

// Types a login into desktop programs, which cannot tell us who they are. For websites the browser extension checks the address.
internal sealed class TypingDesk : IDisposable
{
    private readonly Workspace workspace;
    private readonly IDisposable shortcut;

    public TypingDesk(Workspace workspace, ITypingSystem system)
    {
        this.workspace = workspace;
        this.shortcut = system.Listen(() =>
        {
            var target = system.InFront();
            Dispatcher.UIThread.Post(() => _ = this.TypeAsync(target));
        });
    }

    public void Dispose() => this.shortcut.Dispose();

    private async Task TypeAsync(ITypingTarget? target)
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
                if (await LoginQuestion.AskAsync(this.workspace.Dialogs, LoginFinder.All(vault), string.Empty, Texts.Get("typing.title"), cancellation) is not { } login)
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
