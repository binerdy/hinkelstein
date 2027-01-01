using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hinkelstein.App.Foundation;
using Hinkelstein.App.Frame;

namespace Hinkelstein.App.Entries;

// Entries to open, or to copy from without opening them.
public sealed partial class EntryList(Workspace workspace) : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    public partial IReadOnlyList<EntryItem> Items { get; private set; } = [];

    public bool IsEmpty => this.Items.Count == 0;

    public void Show(IEnumerable<EntryItem> items) => this.Items = [.. items];

    [RelayCommand]
    private void Open(EntryItem item) => workspace.Navigator.Go(new EntryPage(workspace, item.Database.Id, item.Entry.Id));

    [RelayCommand]
    private Task CopyUserNameAsync(EntryItem item) => this.CopyAsync(item, "userName", item.Entry.UserName, isSecret: false);

    [RelayCommand]
    private Task CopyPasswordAsync(EntryItem item) => this.CopyAsync(item, "password", item.Entry.Password, isSecret: true);

    [RelayCommand]
    private Task CopyPublicKeyAsync(EntryItem item) => this.CopyAsync(item, "publicKey", item.PublicKey, isSecret: false);

    [RelayCommand]
    private Task CopyThumbprintAsync(EntryItem item) => this.CopyAsync(item, "thumbprint", item.Thumbprint, isSecret: false);

    [RelayCommand]
    private Task CopySha1ThumbprintAsync(EntryItem item) => this.CopyAsync(item, "sha1Thumbprint", item.Sha1Thumbprint, isSecret: false);

    private Task CopyAsync(EntryItem item, string field, string value, bool isSecret) =>
        new FieldRow(
            Texts.Get($"field.{field}"),
            value,
            isSecret,
            use => workspace.Change(_ => item.Database.NoteUse(item.Entry.Id, use)),
            workspace.Clipboard,
            workspace.Activity).CopyCommand.ExecuteAsync(null);
}
