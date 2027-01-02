using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hinkelstein.App.Devices;
using Hinkelstein.App.Foundation;
using Hinkelstein.App.Frame;
using Hinkelstein.App.Unlocking;
using Hinkelstein.Core.Backups;
using Hinkelstein.Core.Devices;
using Hinkelstein.Core.Vaults;

namespace Hinkelstein.App.Welcome;

public sealed partial class WelcomePage(Workspace workspace) : Page
{
    public override string Title => string.Empty;

    [ObservableProperty]
    public partial string UserName { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string DeviceName { get; set; } = workspace.Platform.DeviceName;

    [RelayCommand]
    private async Task CreateAsync()
    {
        NewVault? created = null;
        var isDone = await workspace.Activity.TouchAsync(async cancellation => created = await Vault.CreateAsync(
            workspace.Place, this.DeviceName, Texts.Format("keys.defaultName", 1), workspace.SecurityKey, cancellation));
        if (!isDone)
        {
            return;
        }

        workspace.Use(created!.Vault);
        workspace.Door!.Enter(created.Open);
        workspace.Open.Profile.Rename(this.UserName);
        workspace.Open.Databases.Create(Texts.Get("database.first"));
        workspace.Door.Rest();
        workspace.Navigator.Start(new RecoveryCodeDesk(workspace).Show(created.RecoveryCode, () => workspace.Enter(isByRecoveryCode: false)));
    }

    [RelayCommand]
    private async Task JoinAsync()
    {
        if (await LinkQuestions.AskForCodeAsync(workspace) is not { } code)
        {
            return;
        }

        Vault? joined = null;
        if (await workspace.Activity.RunAsync("busy.link", async cancellation =>
            joined = await LinkScan.JoinAsync(code, workspace.Place, this.DeviceName, new LinkQuestions(workspace), cancellation)))
        {
            workspace.Use(joined!);
            _ = FirstSync.RunAsync(workspace.Sync, code);
            workspace.Navigator.Start(new LockedPage(workspace));
        }
    }

    [RelayCommand]
    private async Task RestoreAsync()
    {
        PickedFile? backup = null;
        await workspace.Activity.RunAsync("busy.open", async _ => backup = await workspace.Files.OpenAsync(Texts.Get("welcome.restore")));
        if (backup is null)
        {
            return;
        }

        Vault? restored = null;
        if (await workspace.Activity.TouchAsync(async cancellation => restored = await Restorer.RestoreAsync(
            new MemoryStream(backup.Content.ToArray()), workspace.Place, this.DeviceName, new YubiKeyOpener(workspace.SecurityKey), cancellation)))
        {
            workspace.Use(restored!);
            workspace.Navigator.Start(new LockedPage(workspace));
        }
    }
}
