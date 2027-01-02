using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hinkelstein.App.Frame;
using Hinkelstein.Core.Passwords;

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
    private Task CopyUserNameAsync(EntryItem item) => this.CopyAsync(item, "userName", item.Entry.UserName);

    [RelayCommand]
    private async Task CopyPasswordAsync(EntryItem item)
    {
        if (await new EntryDoor(workspace).OpenAsync(item.Database.Id, item.Entry.Id, UseKind.Copied) is { } opened)
        {
            await this.CopyAsync(item, "password", opened.Password);
        }
    }

    [RelayCommand]
    private Task CopyPublicKeyAsync(EntryItem item) => this.CopyAsync(item, "publicKey", item.PublicKey);

    [RelayCommand]
    private Task CopyThumbprintAsync(EntryItem item) => this.CopyAsync(item, "thumbprint", item.Thumbprint);

    [RelayCommand]
    private Task CopySha1ThumbprintAsync(EntryItem item) => this.CopyAsync(item, "sha1Thumbprint", item.Sha1Thumbprint);

    private Task CopyAsync(EntryItem item, string field, string value) => workspace.CopyAsync(FieldName.Of(field, item.Entry.Kind), value);
}
