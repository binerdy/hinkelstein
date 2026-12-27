using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hinkelstein.App.Devices;
using Hinkelstein.App.Entries;
using Hinkelstein.App.Foundation;
using Hinkelstein.App.Frame;
using Hinkelstein.Core.Backups;
using Hinkelstein.Core.Passwords;

namespace Hinkelstein.App.Databases;

public sealed partial class DatabaseSettingsPage(Workspace workspace, string id) : Page
{
    public override string Title => Texts.Get("database.settings");

    [ObservableProperty]
    public partial string Name { get; set; } = workspace.Open.Databases.Find(id)?.Name ?? string.Empty;

    public PasswordRules Rules { get; } = new(workspace.Open.Databases.Find(id)?.Recipe ?? new PasswordRecipe());

    [ObservableProperty]
    public partial IReadOnlyList<Friend> Friends { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<EntryItem> ToChange { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<EntryItem> RecycleBin { get; private set; } = [];

    public bool IsMine => this.Database?.IsMine == true;

    public bool HasNoFriends => this.Friends.Count == 0;

    public bool HasToChange => this.ToChange.Count > 0;

    public bool HasRecycled => this.RecycleBin.Count > 0;

    private Database? Database => workspace.Open.Databases.Find(id);

    public override void Refresh()
    {
        if (this.Database is not { } database)
        {
            return;
        }

        var members = workspace.Open.Sharing.MembersOf(id).Select(member => member.Device).ToHashSet();
        this.Friends = [.. workspace.Open.Devices.OfFriends.Select(friend =>
            new Friend(friend.Id, friend.PersonName.Length > 0 ? $"{friend.PersonName} ({friend.Name})" : friend.Name, members.Contains(friend.Id)))];
        this.ToChange = [.. workspace.Open.Sharing.PasswordsToChange(id).Select(entry => new EntryItem(database, entry, ShowsDatabase: false))];
        this.RecycleBin = [.. database.RecycleBin.Select(entry => new EntryItem(database, entry, ShowsDatabase: false))];
        this.OnPropertyChanged(string.Empty);
    }

    [RelayCommand]
    private void Rename()
    {
        if (this.Name.Trim().Length > 0)
        {
            workspace.Change(vault => vault.Databases.Find(id)!.Rename(this.Name));
            workspace.Activity.Tell(Texts.Get("saved"));
        }
    }

    [RelayCommand]
    private void SaveRules()
    {
        if (!this.Rules.IsUsable)
        {
            workspace.Activity.Warn(this.Rules.Strength);
            return;
        }

        workspace.Change(vault => vault.Databases.Find(id)!.UseRecipe(this.Rules.Recipe));
        workspace.Activity.Tell(Texts.Get("saved"));
    }

    [RelayCommand]
    private Task ToggleFriendAsync(Friend friend) => workspace.ConfirmAsync(
        new Question
        {
            Title = Texts.Format(friend.IsMember ? "sharing.stopWith" : "sharing.shareWith", friend.Name),
            Message = Texts.Get(friend.IsMember ? "sharing.stopHelp" : "sharing.shareHelp"),
            Accept = friend.Action,
            IsDestructive = friend.IsMember,
        },
        confirmation =>
        {
            if (friend.IsMember)
            {
                workspace.Open.Sharing.StopSharing(id, friend.Device, confirmation);
            }
            else
            {
                workspace.Open.Sharing.Share(id, friend.Device, confirmation);
            }
        });

    [RelayCommand]
    private void LinkFriend() => workspace.Navigator.Go(new DevicesPage(workspace));

    [RelayCommand]
    private void OpenEntry(EntryItem item) => workspace.Navigator.Go(new EntryPage(workspace, id, item.Entry.Id));

    [RelayCommand]
    private void Restore(EntryItem item) => workspace.Change(vault => vault.Databases.Find(id)!.Restore(item.Entry.Id));

    [RelayCommand]
    private Task EmptyRecycleBinAsync() => workspace.ConfirmAsync(
        new Question
        {
            Title = Texts.Get("bin.empty"),
            Message = Texts.Format("bin.emptyHelp", this.RecycleBin.Count),
            Accept = Texts.Get("bin.empty"),
            IsDestructive = true,
        },
        confirmation => this.Database!.EmptyRecycleBin(confirmation));

    [RelayCommand]
    private Task ExportAsync() => workspace.ConfirmAsync(
        new Question { Title = Texts.Get("export.title"), Message = Texts.Get("export.help"), Accept = Texts.Get("export.do") },
        async (confirmation, cancellation) =>
        {
            var name = $"{string.Join('_', this.Name.Split(Path.GetInvalidFileNameChars()))}-{TimeProvider.System.GetUtcNow().ToLocalTime():yyyy-MM-dd}.hinkelstein";
            var content = new MemoryStream();
            await Exporter.ExportAsync(workspace.Open, [id], content, confirmation, cancellation);
            if (await workspace.Files.SaveAsync(Texts.Get("export.title"), name, target => target.WriteAsync(content.ToArray(), cancellation).AsTask()))
            {
                workspace.Activity.Tell(Texts.Get("export.done"));
            }
        });

    [RelayCommand]
    private async Task RemoveFromDeviceAsync()
    {
        if (await workspace.ConfirmAsync(
            new Question
            {
                Title = Texts.Format("database.removeHere", this.Name),
                Message = Texts.Get("database.removeHereHelp"),
                Accept = Texts.Get("remove"),
                IsDestructive = true,
            },
            confirmation => workspace.Open.Databases.DeleteFromThisDevice(id, confirmation)))
        {
            workspace.Navigator.Start(new OverviewPage(workspace));
        }
    }

    [RelayCommand]
    private async Task DeleteAsync()
    {
        var question = new Question
        {
            Title = Texts.Format("database.delete", this.Name),
            Message = Texts.Get("database.deleteHelp"),
            InputLabel = Texts.Get("database.deleteType"),
            Accept = Texts.Get("delete"),
            IsDestructive = true,
        };
        if (await workspace.ConfirmAsync(question, confirmation =>
            {
                if (question.Input.Trim() != this.Database!.Name)
                {
                    throw new InvalidOperationException(Texts.Get("database.deleteMismatch"));
                }

                workspace.Open.Databases.DeleteEverywhere(id, confirmation);
            }))
        {
            workspace.Navigator.Start(new OverviewPage(workspace));
        }
    }
}
