using Avalonia.Threading;
using Hinkelstein.App.Foundation;
using Hinkelstein.App.Frame;
using Hinkelstein.Core.Filling;
using Hinkelstein.Core.Shell;
using Hinkelstein.Core.Shell.Ssh;
using Hinkelstein.Core.Vaults;

namespace Hinkelstein.App.Requests;

// Stands between programs and the vault: shows who wants what, then asks for the YubiKey.
public sealed class RequestDesk(Workspace workspace) : ISshApproval, IAsyncDisposable
{
    private ShellHub? shell;
    private SshAgent? ssh;

    public async Task ApplySettingsAsync()
    {
        var settings = workspace.Settings.Current;
        if (settings.AnswersPrograms && this.shell is null)
        {
            this.shell = new ShellHub(this.AnswerAsync);
            this.shell.Start();
        }
        else if (!settings.AnswersPrograms && this.shell is not null)
        {
            await this.shell.DisposeAsync();
            this.shell = null;
        }

        if (settings.AnswersSsh && this.ssh is null)
        {
            this.ssh = new SshAgent(this);
            this.ssh.Start();
        }
        else if (!settings.AnswersSsh && this.ssh is not null)
        {
            await this.ssh.DisposeAsync();
            this.ssh = null;
        }
    }

    public Task<ShellAnswer> AnswerAsync(ShellRequest request, CancellationToken cancellation) => Dispatcher.UIThread.InvokeAsync(async () =>
    {
        if (workspace.Door is not { } door)
        {
            return ShellAnswer.Failed(ShellProblem.NoVault);
        }

        workspace.Platform.BringToFront();
        var answer = ShellAnswer.Failed(ShellProblem.Refused);
        if (await workspace.Dialogs.AskAsync(Describe(request), cancellation))
        {
            await workspace.Activity.TouchAsync(async stop => answer = await door.UseOnceAsync(
                vault => ShellDesk.AnswerAsync(request, vault, logins => this.ChooseAsync(logins, stop), TimeProvider.System), stop));
            workspace.Sync?.NoteChange();
            workspace.Navigator.Current?.Refresh();
        }

        return answer;
    });

    public Task<bool> OpenAsync(Func<OpenVault, Task> conversation, CancellationToken cancellation) => Dispatcher.UIThread.InvokeAsync(async () =>
    {
        if (workspace.Door is not { } door)
        {
            return false;
        }

        workspace.Platform.BringToFront();
        return await workspace.Dialogs.AskAsync(new Question { Title = Texts.Get("request.ssh"), Message = Texts.Get("request.sshHelp"), Accept = Texts.Get("allow"), Refuse = Texts.Get("refuse") }, cancellation)
            && await workspace.Activity.TouchAsync(stop => door.UseOnceAsync(
                async vault =>
                {
                    await conversation(vault);
                    return true;
                },
                stop));
    });

    public async ValueTask DisposeAsync()
    {
        if (this.shell is not null)
        {
            await this.shell.DisposeAsync();
        }

        if (this.ssh is not null)
        {
            await this.ssh.DisposeAsync();
        }
    }

    private static Question Describe(ShellRequest request)
    {
        var (title, wish) = request switch
        {
            SecretRequest secrets => (Texts.Get("request.secrets"), string.Join('\n', secrets.References.Select(reference => $"• {reference}"))),
            TokenRequest token => (Texts.Get("request.token"), $"• {token.Reference}"),
            WebsiteRequest website => (Texts.Format("request.website", WebAddress.HostOf(website.Page)), string.Empty),
            _ => (Texts.Get("request.unknown"), string.Empty),
        };
        return new Question { Title = title, Message = $"{wish}\n\n{Texts.Format("request.purpose", request.Purpose)}".Trim(), Accept = Texts.Get("allow"), Refuse = Texts.Get("refuse") };
    }

    private async Task<FoundLogin?> ChooseAsync(IReadOnlyList<FoundLogin> logins, CancellationToken cancellation)
    {
        var question = new Question
        {
            Title = Texts.Get("request.choose"),
            Choices = [.. logins.Select(login => new Choice(login.Entry.Title, $"{login.Database.Name} · {login.Entry.UserName}", login))],
            Accept = Texts.Get("allow"),
        };
        return await workspace.Dialogs.AskAsync(question, cancellation) ? (FoundLogin)question.Chosen!.Value : null;
    }
}
