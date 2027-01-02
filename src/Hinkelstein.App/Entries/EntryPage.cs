using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hinkelstein.App.Foundation;
using Hinkelstein.App.Frame;
using Hinkelstein.Core.Filling;
using Hinkelstein.Core.Passwords;

namespace Hinkelstein.App.Entries;

public sealed partial class EntryPage(Workspace workspace, string databaseId, string id) : Page
{
    private const int ShownHistory = 20;

    public override string Title => this.Entry?.Title ?? string.Empty;

    public string Group => this.Entry?.Group ?? string.Empty;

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

    public bool HasSshKey => this.Entry is { Kind: EntryKind.KeyPair, PrivateKey.Length: > 0 };

    private Database? Database => workspace.Open.Databases.Find(databaseId);

    private Entry? Entry => this.Database?.Find(id);

    public override void Refresh()
    {
        if (this.Database is not { } database || this.Entry is not { } entry)
        {
            return;
        }

        this.Fields = [.. this.DescribeFields(entry)];
        this.Warning = CertificateExpiry.Warn(entry);
        this.Attachments = database.AttachmentsOf(id);
        this.Conflicts.Show(database, entry);
        this.ShowHistory();
        this.OnPropertyChanged(nameof(this.Title));
        this.OnPropertyChanged(nameof(this.Group));
        this.OnPropertyChanged(nameof(this.IsUseOnly));
        this.OnPropertyChanged(nameof(this.HasSshKey));
    }

    [RelayCommand]
    private void Edit() => workspace.Navigator.Go(new EntryEditorPage(workspace, databaseId, id, string.Empty));

    [RelayCommand]
    private void Delete()
    {
        workspace.Navigator.Back();
        workspace.Change(vault => vault.Databases.Find(databaseId)!.MoveToRecycleBin(id));
        workspace.Activity.Tell(Texts.Get("entry.inBin"));
    }

    [RelayCommand]
    private Task CopySshKeyAsync() => workspace.Activity.RunAsync("busy.open", async _ =>
    {
        await workspace.Clipboard.CopyAsync(KeyPair.PrintForSsh(this.Entry!.PrivateKey));
        workspace.Activity.Tell(Texts.Get("entry.sshCopied"));
    });

    [RelayCommand]
    private Task AttachAsync() => workspace.Activity.RunAsync("busy.open", async _ =>
    {
        if (await workspace.Files.OpenAsync(Texts.Get("attachment.add")) is { } file)
        {
            workspace.Change(vault => vault.Databases.Find(databaseId)!.Attach(id, file.Name, file.Content.Span));
        }
    });

    // The copy leaves the vault unencrypted, so it takes the YubiKey and a clear warning.
    [RelayCommand]
    private Task SaveAttachmentAsync(Attachment attachment) => workspace.ConfirmAsync(
        new Question { Title = Texts.Format("attachment.save", attachment.Name), Message = Texts.Get("attachment.saveHelp"), Accept = Texts.Get("save") },
        async (_, cancellation) =>
        {
            using var content = this.Database!.OpenAttachment(attachment.Id) ?? throw new IOException(Texts.Get("attachment.missing"));
            if (await workspace.Files.SaveAsync(attachment.Name, attachment.Name, target => target.WriteAsync(content.Span.ToArray(), cancellation).AsTask()))
            {
                this.Database.NoteUse(id, UseKind.AttachmentOpened);
            }
        });

    [RelayCommand]
    private Task DeleteAttachmentAsync(Attachment attachment) => workspace.ConfirmAsync(
        new Question { Title = Texts.Format("attachment.delete", attachment.Name), Message = Texts.Get("noWayBack"), Accept = Texts.Get("delete"), IsDestructive = true },
        confirmation => this.Database!.DeleteAttachment(attachment.Id, confirmation));

    private IEnumerable<FieldRow> DescribeFields(Entry entry)
    {
        (string Label, string Value, bool IsSecret)[] fields =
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
            .Where(field => field.Value.Length > 0 && !(entry.UseOnly && field.IsSecret))
            .Select(field => new FieldRow(FieldName.Of(field.Label, entry.Kind), field.Value, field.IsSecret, this.NoteUse, workspace.Clipboard, workspace.Activity));
    }

    private void NoteUse(UseKind kind)
    {
        this.Database!.NoteUse(id, kind);
        workspace.Sync?.NoteChange();
        this.ShowHistory();
    }

    private void ShowHistory()
    {
        var uses = this.Database!.UsesOf(id).Select(use => new HistoryLine(use.PersonName, Texts.Get($"use.{use.Kind}"), Texts.Ago(use.At), use.At));
        var edits = this.Database.HistoryOf(id)
            .GroupBy(edit => (edit.At.UtcTicks / TimeSpan.TicksPerSecond, edit.PersonName))
            .Select(edit => new HistoryLine(
                edit.First().PersonName,
                edit.Any(change => change.Field == "kind") ? Texts.Get("history.created") : Texts.Format("history.changed", string.Join(", ", edit.Select(change => FieldName.Of(change.Field, this.Entry!.Kind)).Distinct())),
                Texts.Ago(edit.First().At),
                edit.First().At));
        this.History = [.. uses.Concat(edits).OrderByDescending(line => line.At).Take(ShownHistory)];
    }
}
