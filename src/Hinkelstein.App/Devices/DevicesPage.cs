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

    public bool HasNoFriends => this.Friends.Count == 0;

    public override void Refresh()
    {
        var devices = workspace.Open.Devices;
        this.Mine = [this.Describe(devices.ThisDevice, isThisDevice: true), .. devices.Mine.Select(device => this.Describe(device, isThisDevice: false))];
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

        var page = new SyncPage(workspace, hub);
        workspace.Navigator.Go(page);
        await page.StartAsync();
    }

    [RelayCommand]
    private async Task ShowCodeAsync()
    {
        using var offer = new LinkOffer(workspace.Open);
        using var closing = new CancellationTokenSource();
        var question = new Question
        {
            Title = Texts.Get("link.show"),
            Message = Texts.Get("link.showHelp"),
            QrCode = offer.Code,
            Accept = Texts.Get("link.copy"),
            Refuse = Texts.Get("cancel"),
        };
        await workspace.Activity.RunAsync("busy.link", async cancellation =>
        {
            using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
            var linking = offer.AcceptAsync(new LinkQuestions(workspace), stop.Token);
            _ = this.WatchCodeAsync(question, offer.Code, stop, closing.Token);
            try
            {
                var device = await linking;
                workspace.Change(vault => vault.Refresh());
                workspace.Activity.Tell(Texts.Format("link.done", device.Name));
            }
            finally
            {
                await closing.CancelAsync();
            }
        });
    }

    [RelayCommand]
    private async Task EnterCodeAsync()
    {
        if (await LinkQuestions.AskForCodeAsync(workspace) is not { } code)
        {
            return;
        }

        await workspace.Activity.RunAsync("busy.link", async cancellation =>
        {
            var device = await LinkScan.LinkAsync(code, workspace.Open, new LinkQuestions(workspace), cancellation);
            workspace.Change(vault => vault.Refresh());
            workspace.Activity.Tell(Texts.Format("link.done", device.Name));
        });
    }

    [RelayCommand]
    private async Task RenameAsync(DeviceRow row)
    {
        var question = new Question { Title = Texts.Get("device.rename"), InputLabel = Texts.Get("name"), Input = row.Name, Accept = Texts.Get("save") };
        if (await workspace.AskAsync(question) && question.Input.Trim().Length > 0)
        {
            workspace.Change(vault => vault.Devices.Rename(row.Device.Id, question.Input));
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

    // The dialog stays open until the other device answers; copying the code must not close it.
    private async Task WatchCodeAsync(Question question, string code, CancellationTokenSource stop, CancellationToken closing)
    {
        while (!closing.IsCancellationRequested)
        {
            if (!await workspace.Dialogs.AskAsync(question, closing))
            {
                break;
            }

            await workspace.Clipboard.CopyAsync(code);
            question = question.Again();
        }

        if (!closing.IsCancellationRequested)
        {
            await stop.CancelAsync();
        }
    }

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
