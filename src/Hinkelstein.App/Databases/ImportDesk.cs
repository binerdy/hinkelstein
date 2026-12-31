using Hinkelstein.App.Foundation;
using Hinkelstein.App.Frame;
using Hinkelstein.Core.Backups;
using Hinkelstein.Core.Foundation.Programs;
using Hinkelstein.Core.Importing;
using Hinkelstein.Core.Passwords;
using Hinkelstein.Core.Vaults;

namespace Hinkelstein.App.Databases;

// Takes in our own exports as well as what other password managers leave behind.
internal sealed class ImportDesk(Workspace workspace)
{
    private const string OwnExtension = ".hinkelstein";

    public async Task ImportAsync()
    {
        // Phones have neither pass nor GnuPG.
        if (!workspace.Platform.HasShell)
        {
            await this.ImportFileAsync();
            return;
        }

        var file = new Choice(Texts.Get("import.file"), Texts.Get("import.file.help"), new object());
        var store = new Choice(Texts.Get("import.store"), Texts.Get("import.store.help"), new object());
        var question = new Question { Title = Texts.Get("import.where"), Choices = [file, store], Chosen = file };
        if (await workspace.AskAsync(question))
        {
            await (question.Chosen == store ? this.ImportStoreAsync(GnuPG.Find()) : this.ImportFileAsync());
        }
    }

    internal async Task ImportStoreAsync(GnuPG? gpg)
    {
        string? folder = null;
        IReadOnlyList<ImportCandidate> candidates = [];
        var isRead = await workspace.Activity.RunAsync("busy.open", async cancellation =>
        {
            folder = await workspace.Files.ChooseLocalFolderAsync(Texts.Get("import.store.help"), PasswordStore.FindUsual());
            candidates = folder is null ? [] : await Task.Run(() => PasswordStore.Open(folder, gpg ?? throw new ImportException(ImportProblem.NoGnuPG)), cancellation);
        });
        if (isRead && folder is not null)
        {
            this.Show(new ImportSource("pass", candidates, [], Texts.Get("import.storeStays")));
        }
    }

    private async Task ImportFileAsync()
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
        if (await workspace.Activity.RunAsync("busy.import", async cancellation =>
            result = await Task.Run(() => Importer.Read(file.Content, password, cancellation), cancellation).WaitAsync(cancellation)))
        {
            this.Show(new ImportSource(
                Path.GetFileNameWithoutExtension(file.Name), [.. result!.Entries.Select(ImportCandidate.From)], result.Unsupported, Texts.Get("import.deleteFile")));
        }
    }

    // The vault may have locked itself while the file was read.
    private void Show(ImportSource source)
    {
        if (workspace.IsOpen)
        {
            workspace.Navigator.Go(new ImportPage(workspace, source));
        }
    }
}
