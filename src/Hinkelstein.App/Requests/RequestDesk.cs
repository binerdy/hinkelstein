using System.Globalization;
using Avalonia.Threading;
using Hinkelstein.App.Foundation;
using Hinkelstein.App.Frame;
using Hinkelstein.Core.Filling;
using Hinkelstein.Core.Passkeys;
using Hinkelstein.Core.Shell;
using Hinkelstein.Core.Shell.Signing;
using Hinkelstein.Core.Shell.Ssh;
using Hinkelstein.Core.Vaults;

namespace Hinkelstein.App.Requests;

// Stands between programs and the vault: shows who wants what, then asks for the YubiKey.
public sealed class RequestDesk(Workspace workspace) : ISshApproval, ISigningApproval, IAsyncDisposable
{
    private const int LongestPurpose = 300;

    private ShellHub? shell;
    private SshAgent? ssh;
    private SigningAgent? signing;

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

        if (settings.AnswersSigning && this.signing is null)
        {
            this.signing = new SigningAgent(this);
            this.signing.Start();
        }
        else if (!settings.AnswersSigning && this.signing is not null)
        {
            await this.signing.DisposeAsync();
            this.signing = null;
        }
    }

    public Task<ShellAnswer> AnswerAsync(ShellRequest request, CancellationToken cancellation) => Dispatcher.UIThread.InvokeAsync(async () =>
    {
        if (workspace.Door is not { } door)
        {
            return ShellAnswer.Failed(ShellProblem.NoVault);
        }

        if (!RequestLimits.Allow(request))
        {
            return ShellAnswer.Failed(ShellProblem.Unreadable);
        }

        workspace.Platform.BringToFront();
        var answer = ShellAnswer.Failed(ShellProblem.Refused);
        if (await workspace.Dialogs.AskAsync(Describe(request), cancellation))
        {
            await workspace.Activity.TouchAsync(async stop => answer = await door.UseOnceAsync(
                vault => request is PasskeyRequest passkey
                    ? ShellDesk.AnswerAsync(passkey, vault, new PasskeyQuestions(workspace.Dialogs, stop))
                    : ShellDesk.AnswerAsync(request, vault, logins => LoginQuestion.AskAsync(workspace.Dialogs, logins, string.Empty, Texts.Get("allow"), stop), TimeProvider.System),
                stop));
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

    public Task<bool> AllowAsync(SshPurpose purpose, CancellationToken cancellation) => Dispatcher.UIThread.InvokeAsync(() =>
        workspace.Dialogs.AskAsync(
            new Question
            {
                Title = Texts.Get("request.ssh"),
                Message = Texts.Format(purpose.IsLogin ? "request.sshLogin" : "request.sshFile", OneLine(purpose.Name), OneLine(purpose.KeyTitle)),
                Accept = Texts.Get("allow"),
                Refuse = Texts.Get("refuse"),
            },
            cancellation));

    public Task<bool> OpenAsync(string purpose, Func<OpenVault, Task> conversation, CancellationToken cancellation) => Dispatcher.UIThread.InvokeAsync(async () =>
    {
        if (workspace.Door is not { } door)
        {
            return false;
        }

        workspace.Platform.BringToFront();
        var question = new Question
        {
            Title = Texts.Get("request.signing"),
            Message = $"{Texts.Format("request.purpose", Shorten(OneLine(purpose)))}\n\n{Texts.Get("request.signingHelp")}",
            Accept = Texts.Get("allow"),
            Refuse = Texts.Get("refuse"),
        };
        if (!await workspace.Dialogs.AskAsync(question, cancellation))
        {
            return false;
        }

        // The program may take minutes, so the user waits only until the vault is open.
        var opened = new TaskCompletionSource();
        var use = Task.FromResult(false);
        var isOpen = await workspace.Activity.TouchAsync(async stop =>
        {
            use = door.UseOnceAsync(
                async vault =>
                {
                    opened.SetResult();
                    await conversation(vault);
                    return true;
                },
                stop);
            await await Task.WhenAny(opened.Task, use);
        });
        if (!isOpen || !await use)
        {
            return false;
        }

        workspace.Sync?.NoteChange();
        workspace.Navigator.Current?.Refresh();
        return true;
    });

    public Task<bool> AllowAsync(string keyTitle, CancellationToken cancellation) => Dispatcher.UIThread.InvokeAsync(() =>
        workspace.Dialogs.AskAsync(
            new Question
            {
                Title = Texts.Get("request.signing"),
                Message = Texts.Format("request.signingKey", OneLine(keyTitle)),
                Accept = Texts.Get("allow"),
                Refuse = Texts.Get("refuse"),
            },
            cancellation));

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

        if (this.signing is not null)
        {
            await this.signing.DisposeAsync();
        }
    }

    private static Question Describe(ShellRequest request)
    {
        var (title, wish) = request switch
        {
            SecretRequest { References: [_] } secret => (Texts.Get("request.secrets"), Bullet(secret.References[0])),
            SecretRequest secrets => (Texts.Format("request.manySecrets", secrets.References.Count), string.Join('\n', secrets.References.Select(Bullet))),
            TokenRequest token => (Texts.Get("request.token"), Describe(token)),
            WebsiteRequest website => (Texts.Format("request.website", WebAddress.HostOf(website.Page)), string.Empty),
            PasskeyRequest { IsNew: true } passkey => (Texts.Format("request.passkeyNew", WebAddress.HostOf(passkey.Page)), Bullet(Shorten(PasskeyDesk.AccountIn(passkey.Options) ?? string.Empty))),
            PasskeyRequest passkey => (Texts.Format("request.passkey", WebAddress.HostOf(passkey.Page)), string.Empty),
            _ => (Texts.Get("request.unknown"), string.Empty),
        };
        return new Question { Title = title, Message = $"{wish}\n\n{Texts.Format("request.purpose", Shorten(OneLine(request.Purpose)))}".Trim(), Accept = Texts.Get("allow"), Refuse = Texts.Get(request is PasskeyRequest ? "request.passkeyOther" : "refuse") };
    }

    // From the request itself, not from what the program says about it.
    private static string Describe(TokenRequest token)
    {
        var content = token.Content;
        (string Name, string? Value)[] lines =
        [
            ("key", token.Reference),
            ("audience", content.Audience),
            ("subject", content.Subject),
            ("issuer", content.Issuer),
            ("lifetime", (content.LifetimeSeconds / 60.0).ToString("0.#", CultureInfo.CurrentCulture)),
            ("keyId", content.KeyId),
            ("claims", content.Claims),
        ];
        return string.Join('\n', lines.Where(line => !string.IsNullOrEmpty(line.Value)).Select(line => Bullet(Texts.Format($"token.{line.Name}", line.Value))));
    }

    private static string Bullet(string text) => $"• {OneLine(text)}";

    // Line breaks would let a program push the truth out of sight or fake a line of ours.
    private static string OneLine(string? text) =>
        string.Concat((text ?? string.Empty).Select(character => char.IsControl(character) || char.GetUnicodeCategory(character) is UnicodeCategory.Format or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator ? ' ' : character));

    private static string Shorten(string text) => text.Length > LongestPurpose ? $"{text[..LongestPurpose]}…" : text;
}
