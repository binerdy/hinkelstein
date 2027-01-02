using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hinkelstein.App.Foundation;
using Hinkelstein.App.Frame;
using Hinkelstein.Core.Filling;
using Hinkelstein.Core.Passwords;

namespace Hinkelstein.App.Entries;

// Shows what the list knows. The first secret the user asks for costs a touch, which opens the whole entry until they leave.
public sealed partial class EntryPage(Workspace workspace, string databaseId, string id) : Page
{
    private const int ShownHistory = 20;

    private Entry? opened;

    public override string Title => this.Entry?.Title ?? string.Empty;

    public string Group => this.Entry?.Group ?? string.Empty;

    public bool IsOpened => this.opened is not null;

    [ObservableProperty]
    public partial IReadOnlyList<FieldRow> Fields { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<Attachment> Attachments { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<HistoryLine> History { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasWarning))]
    public partial string Warning { get; private set; } = string.Empty;

    public bool HasWarning => this.Warning.Length > 0;

    public ConflictList Conflicts { get; } = new(workspace);

    public bool IsUseOnly => this.Entry?.UseOnly == true;

    public bool HasSshKey => this.Entry is { Kind: EntryKind.KeyPair, HasPrivateKey: true };

    private Database? Database => workspace.Open.Databases.Find(databaseId);

    private Entry? Entry => this.Database?.Find(id);

    public override void Refresh()
    {
        if (this.Database is not { } database || this.Entry is not { } entry)
        {
            return;
        }

        // What was opened before a change is out of date.
        this.opened = this.opened?.EditedAt == entry.EditedAt ? this.opened : null;
        this.ShowFields(entry);
        this.Warning = CertificateExpiry.Warn(entry);
        this.Attachments = database.AttachmentsOf(id);
        this.Conflicts.Show(database, entry);
        this.ShowHistory(database, entry);
        this.OnPropertyChanged(nameof(this.Title));
        this.OnPropertyChanged(nameof(this.Group));
        this.OnPropertyChanged(nameof(this.IsUseOnly));
        this.OnPropertyChanged(nameof(this.HasSshKey));
    }

    public override void Forget()
    {
        this.Leave();
        this.Refresh();
    }

    public override void Leave()
    {
        this.opened = null;
        this.Fields = [];
        this.Conflicts.Forget();
    }

    // Everything the entry has. A value of null is one that only the YubiKey brings.
    private static IEnumerable<(string Name, string? Value, bool IsSecret)> Describe(Entry entry, bool isOpened)
    {
        (string Name, string Value, bool IsSecret)[] fields =
        [
            ("userName", entry.UserName, false),
            ("password", entry.Password, true),
            ("passkey", entry.Passkey is { } passkey ? $"{passkey.Site} · {passkey.UserName}" : string.Empty, false),
            ("website", WebAddress.Shorten(entry.Website), false),
            ("publicKey", entry.PublicKey.Length > 0 ? entry.PublicKey : KeyPair.PublicKeyOf(entry.Certificate), false),
            ("privateKey", entry.PrivateKey, true),
            ("certificate", entry.Certificate, false),
            ("thumbprint", KeyPair.ThumbprintOf(entry.Certificate), false),
            ("sha1Thumbprint", KeyPair.Sha1ThumbprintOf(entry.Certificate), false),
            ("validUntil", KeyPair.ExpiryOf(entry.Certificate) is { } expiry ? Texts.Date(expiry) : string.Empty, false),
            ("notes", entry.Notes, entry.Kind == EntryKind.Note),
        ];
        return fields
            .Where(field => (field.Value.Length > 0 || entry.Withheld.Contains(field.Name)) && !(entry.UseOnly && field.IsSecret))
            .Select(field => (field.Name, !isOpened && (field.IsSecret || field.Value.Length == 0) ? null : field.Value, field.IsSecret));
    }

    [RelayCommand]
    private async Task EditAsync()
    {
        if (await this.OpenAsync(UseKind.Revealed))
        {
            workspace.Navigator.Go(new EntryEditorPage(workspace, databaseId, this.opened));
        }
    }

    [RelayCommand]
    private async Task DeleteAsync()
    {
        if (await workspace.ChangeAsync(vault => vault.Databases.Find(databaseId)!.MoveToRecycleBin(id)))
        {
            workspace.Navigator.Back();
            workspace.Activity.Tell(Texts.Get("entry.inBin"));
        }
    }

    [RelayCommand]
    private async Task CopySshKeyAsync()
    {
        if (this.Entry!.PublicKey.Length > 0 || await this.OpenAsync(UseKind.Revealed))
        {
            await workspace.Activity.RunAsync("busy.open", async _ =>
            {
                var source = this.opened ?? this.Entry;
                await workspace.Clipboard.CopyAsync(KeyPair.PrintForSsh(source.PublicKey.Length > 0 ? source.PublicKey : source.PrivateKey));
                workspace.Activity.Tell(Texts.Get("entry.sshCopied"));
            });
        }
    }

    [RelayCommand]
    private async Task AttachAsync()
    {
        PickedFile? file = null;
        await workspace.Activity.RunAsync("busy.open", async _ => file = await workspace.Files.OpenAsync(Texts.Get("attachment.add")));
        if (file is not null)
        {
            await workspace.ChangeAsync(vault => vault.Databases.Find(databaseId)!.Attach(id, file.Name, file.Content.Span));
        }
    }

    // The copy leaves the vault unencrypted, so it takes the YubiKey and a clear warning.
    [RelayCommand]
    private Task SaveAttachmentAsync(Attachment attachment) => workspace.ConfirmAsync(
        new Question { Title = Texts.Format("attachment.save", attachment.Name), Message = Texts.Get("attachment.saveHelp"), Accept = Texts.Get("save") },
        async (_, cancellation) =>
        {
            var database = this.Database!;
            using var content = database.OpenAttachment(attachment.Id) ?? throw new IOException(Texts.Get("attachment.missing"));
            if (await workspace.Files.SaveAsync(attachment.Name, attachment.Name, target => target.WriteAsync(content.Span.ToArray(), cancellation).AsTask()))
            {
                database.NoteUse(id, UseKind.AttachmentOpened);
            }
        });

    [RelayCommand]
    private Task DeleteAttachmentAsync(Attachment attachment) => workspace.ConfirmAsync(
        new Question { Title = Texts.Format("attachment.delete", attachment.Name), Message = Texts.Get("noWayBack"), Accept = Texts.Get("delete"), IsDestructive = true },
        confirmation => this.Database!.DeleteAttachment(attachment.Id, confirmation));

    private async Task<bool> OpenAsync(UseKind use)
    {
        if (this.opened is null && await new EntryDoor(workspace).OpenAsync(databaseId, id, use) is { } entry && workspace.Navigator.Current == this)
        {
            this.opened = entry;
            this.ShowFields(entry);
        }

        return this.opened is not null;
    }

    // Keeps the rows if it can, because one of them may be waiting for its value.
    private void ShowFields(Entry entry)
    {
        var fields = Describe(this.opened ?? entry, this.IsOpened).ToList();
        if (string.Join(',', this.Fields.Select(row => row.Name)) != string.Join(',', fields.Select(field => field.Name)))
        {
            this.Fields = [.. fields.Select(field => new FieldRow(field.Name, FieldName.Of(field.Name, entry.Kind), field.IsSecret, this.OpenAsync, workspace.CopyAsync))];
        }

        foreach (var (row, field) in this.Fields.Zip(fields))
        {
            row.Fill(field.Value);
        }
    }

    private void ShowHistory(Database database, Entry entry)
    {
        var uses = database.UsesOf(id).Select(use => new HistoryLine(use.PersonName, Texts.Get($"use.{use.Kind}"), Texts.Ago(use.At), use.At));
        var edits = database.HistoryOf(id)
            .GroupBy(edit => (edit.At.UtcTicks / TimeSpan.TicksPerSecond, edit.PersonName))
            .Select(edit => new HistoryLine(
                edit.First().PersonName,
                edit.Any(change => change.Field == "kind") ? Texts.Get("history.created") : Texts.Format("history.changed", string.Join(", ", edit.Select(change => FieldName.Of(change.Field, entry.Kind)).Distinct())),
                Texts.Ago(edit.First().At),
                edit.First().At));
        this.History = [.. uses.Concat(edits).OrderByDescending(line => line.At).Take(ShownHistory)];
    }
}
