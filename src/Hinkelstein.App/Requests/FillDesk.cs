using Hinkelstein.App.Foundation;
using Hinkelstein.App.Frame;
using Hinkelstein.Core.Filling;
using Hinkelstein.Core.Passwords;
using Hinkelstein.Core.Vaults;

namespace Hinkelstein.App.Requests;

// Serves the autofill of the phone: every login that leaves or enters the vault costs one YubiKey confirmation.
public sealed class FillDesk(Workspace workspace)
{
    public async Task<FilledLogin?> FillAsync(string address)
    {
        FilledLogin? filled = null;
        await this.UseOnceAsync(async (vault, cancellation) =>
        {
            if (await this.FindAsync(vault, address, cancellation) is not { } login)
            {
                return;
            }

            login.Database.NoteUse(login.Entry.Id, UseKind.Filled);
            filled = new FilledLogin(login.Entry.UserName, login.Entry.Password);
        });
        return filled;
    }

    public async Task<bool> SaveAsync(string address, string userName, string password)
    {
        var place = WebAddress.HostOf(address);
        var question = new Question { Title = Texts.Get("fill.save"), Message = $"{place}\n{userName}", Accept = Texts.Get("save") };
        return await workspace.AskAsync(question) && await this.UseOnceAsync(async (vault, cancellation) =>
        {
            if (LoginFinder.For(address, vault).FirstOrDefault(login => login.Entry.UserName == userName) is { } known)
            {
                known.Database.Edit(known.Entry.Id, known.Entry with { Password = password });
                return;
            }

            if (await this.ChooseDatabaseAsync(vault, cancellation) is { } database)
            {
                database.Add(new EntryDraft { Title = place, UserName = userName, Password = password, Website = address });
            }
        });
    }

    private async Task<bool> UseOnceAsync(Func<OpenVault, CancellationToken, Task> use)
    {
        if (workspace.Door is not { } door)
        {
            return false;
        }

        var isDone = await workspace.Activity.TouchAsync(cancellation => door.UseOnceAsync(
            async vault =>
            {
                await use(vault, cancellation);
                return true;
            },
            cancellation));
        workspace.Sync?.NoteChange();
        return isDone;
    }

    private async Task<FoundLogin?> FindAsync(OpenVault vault, string address, CancellationToken cancellation)
    {
        var known = LoginFinder.For(address, vault);
        if (known is [var only])
        {
            return only;
        }

        var accept = Texts.Get("fill.fill");
        if (known.Count > 0)
        {
            return await LoginQuestion.AskAsync(workspace.Dialogs, known, WebAddress.HostOf(address), accept, cancellation);
        }

        var all = LoginFinder.All(vault);
        var place = WebAddress.HostOf(address);
        var message = all.Any(login => WebAddress.IsImpostor(login.Entry.Website, address)) ? Texts.Format("fill.impostor", place) : Texts.Format("fill.unknown", place);
        var chosen = await LoginQuestion.AskAsync(workspace.Dialogs, all, message, accept, cancellation);
        chosen?.Database.Edit(chosen.Entry.Id, chosen.Entry with { Website = $"{chosen.Entry.Website} {address}".Trim() });
        return chosen;
    }

    private async Task<Database?> ChooseDatabaseAsync(OpenVault vault, CancellationToken cancellation)
    {
        var databases = vault.Databases.All;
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
        return await workspace.Dialogs.AskAsync(question, cancellation) ? (Database)question.Chosen!.Value : null;
    }
}
