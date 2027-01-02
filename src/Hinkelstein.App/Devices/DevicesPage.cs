using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hinkelstein.App.Foundation;
using Hinkelstein.App.Frame;
using Hinkelstein.Core.Devices;

namespace Hinkelstein.App.Devices;

public sealed partial class DevicesPage(Workspace workspace) : Page
{
    public override string Title => Texts.Get("devices.title");

    [ObservableProperty]
    public partial IReadOnlyList<DeviceRow> Mine { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoFriends))]
    public partial IReadOnlyList<DeviceRow> Friends { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<string> Leaving { get; private set; } = [];

    public bool HasNoFriends => this.Friends.Count == 0;

    public override void Refresh()
    {
        var devices = workspace.Open.Devices;
        this.Mine = [this.Describe(devices.ThisDevice, isThisDevice: true), .. devices.Mine.Select(device => this.Describe(device, isThisDevice: false))];
        this.Leaving = [.. devices.StillWithCopy.Select(name => Texts.Format("device.leaving", name))];
        this.Friends = [.. devices.OfFriends.Select(device => this.Describe(device, isThisDevice: false))];
    }

    public override void NotePresence() => this.Refresh();

    [RelayCommand]
    private async Task SyncNowAsync()
    {
        if (workspace.Sync is not { } hub)
        {
            workspace.Activity.Warn(Texts.Get("problem.sync"));
            return;
        }

        // The internet is enough for this.
        if (!await workspace.AskForNetworkAsync(isEssential: false))
        {
            return;
        }

        var page = new SyncPage(workspace, hub);
        workspace.Navigator.Go(page);
        await page.StartAsync();
    }

    [RelayCommand]
    private async Task ShowCodeAsync()
    {
        if (!await workspace.AskForNetworkAsync())
        {
            return;
        }

        var page = new LinkPage(workspace);
        workspace.Navigator.Go(page);
        await page.ShowCodeAsync();
    }

    [RelayCommand]
    private async Task EnterCodeAsync()
    {
        if (await LinkQuestions.AskForCodeAsync(workspace) is not { } code)
        {
            return;
        }

        LinkedDevice? device = null;
        if (await workspace.WakeAsync(async cancellation =>
        {
            workspace.Activity.Continue("busy.link");
            device = await LinkScan.LinkAsync(code, workspace.Open, new LinkQuestions(workspace), cancellation);
        }))
        {
            workspace.Activity.Tell(Texts.Format("link.done", device!.Name));
            _ = FirstSync.RunAsync(workspace.Sync, code);
        }
    }

    [RelayCommand]
    private async Task RenameAsync(DeviceRow row)
    {
        var question = new Question { Title = Texts.Get("device.rename"), InputLabel = Texts.Get("name"), Input = row.Name, Accept = Texts.Get("save") };
        if (await workspace.AskAsync(question) && question.Input.Trim().Length > 0)
        {
            await workspace.ChangeAsync(vault => vault.Devices.Rename(row.Device.Id, question.Input));
        }
    }

    [RelayCommand]
    private void ChooseDatabases(DeviceRow row) => workspace.Navigator.Go(new DeviceDatabasesPage(workspace, row.Device));

    [RelayCommand]
    private Task RemoveAsync(DeviceRow row) => workspace.ConfirmAsync(
        new Question
        {
            Title = Texts.Format("device.remove", row.Name),
            Message = Texts.Get(row.Device.IsMine ? "device.removeMineHelp" : "device.removeFriendHelp"),
            Accept = Texts.Get("remove"),
            IsDestructive = true,
        },
        confirmation => workspace.Open.Devices.Remove(row.Device.Id, confirmation));

    private DeviceRow Describe(LinkedDevice device, bool isThisDevice)
    {
        var names = workspace.Open.Databases.All
            .Where(database => device.IsMine
                ? device.Databases?.Contains(database.Id) ?? true
                : database.Owner == device.Person || workspace.Open.Sharing.MembersOf(database.Id).Any(member => member.Device == device.Id))
            .Select(database => database.Name);
        return new DeviceRow(device, workspace.Sync?.IsOnline(device.Id) == true, isThisDevice, [.. names]);
    }
}
