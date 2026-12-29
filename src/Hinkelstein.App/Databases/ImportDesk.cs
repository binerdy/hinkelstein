using Hinkelstein.App.Foundation;
using Hinkelstein.App.Frame;
using Hinkelstein.Core.Backups;
using Hinkelstein.Core.Importing;
using Hinkelstein.Core.Passwords;
using Hinkelstein.Core.Vaults;

namespace Hinkelstein.App.Databases;

// Takes in our own exports as well as files of other password managers.
internal sealed class ImportDesk(Workspace workspace)
{
    private const string OwnExtension = ".hinkelstein";

    public async Task ImportAsync()
    {
        PickedFile? file = null;
        await workspace.Activity.RunAsync("busy.open", async _ => file = await workspace.Files.OpenAsync(Texts.Get("import.title"), workspace.Settings.Current.TransferFolder));
        if (file is null)
        {
            return;
        }

        if (file.Name.EndsWith(OwnExtension, StringComparison.OrdinalIgnoreCase))
        {
            await this.ImportExportAsync(file);
        }
        else
        {
            await this.ImportForeignAsync(file);
        }
    }

    private static string Describe(IReadOnlyList<SkippedItem> skipped)
    {
        var lines = skipped.Select(item => $"• {item.Title}: {Texts.Get($"import.skipped.{item.Reason}")}");
        var details = skipped.Count > 0 ? $"{Texts.Get("import.skipped")}\n{string.Join('\n', lines)}\n\n" : string.Empty;
        return details + Texts.Get("import.deleteFile");
    }

    private async Task ImportExportAsync(PickedFile file)
    {
        IReadOnlyList<Database> imported = [];
        if (await workspace.Activity.TouchAsync(async cancellation => imported = await Restorer.ImportAsync(
            new MemoryStream(file.Content.ToArray()), workspace.Open, new YubiKeyOpener(workspace.SecurityKey), cancellation)))
        {
            workspace.Change(vault => vault.Refresh());
            workspace.Activity.Tell(Texts.Format("import.databases", string.Join(", ", imported.Select(database => database.Name))));
        }
    }

    private async Task ImportForeignAsync(PickedFile file)
    {
        var password = string.Empty;
        if (Importer.NeedsPassword(file.Content.Span))
        {
            var question = new Question { Title = file.Name, Message = Texts.Get("import.password"), InputLabel = Texts.Get("entry.password"), IsSecret = true };
            if (!await workspace.AskAsync(question))
            {
                return;
            }

            password = question.Input;
        }

        ImportResult? result = null;
        if (!await workspace.Activity.RunAsync("busy.import", async cancellation =>
            result = await Task.Run(() => Importer.Read(file.Content, password, cancellation), cancellation).WaitAsync(cancellation)))
        {
            return;
        }

        workspace.Change(vault => result!.AddTo(vault.Databases.Create(Path.GetFileNameWithoutExtension(file.Name))));
        await workspace.AskAsync(new Question { Title = Texts.Format("import.done", result!.Entries.Count), Message = Describe(result.Skipped), Refuse = string.Empty });
    }
}
