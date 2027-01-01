using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using Hinkelstein.App.Databases;
using Hinkelstein.App.Devices;
using Hinkelstein.App.Foundation;
using Hinkelstein.App.Settings;
using Hinkelstein.App.Unlocking;
using Hinkelstein.App.Updating;
using Hinkelstein.App.Welcome;
using Hinkelstein.Core.Backups;
using Hinkelstein.Core.Devices;
using Hinkelstein.Core.Foundation.SecurityKeys;
using Hinkelstein.Core.Syncing;
using Hinkelstein.Core.Vaults;

namespace Hinkelstein.App.Frame;

// What all pages share: the vault, whether it is open, and the ways to talk to the user.
public sealed class Workspace : ObservableObject, IAsyncDisposable
{
    private static readonly TimeSpan PatienceAfterLeaving = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan ChoreInterval = TimeSpan.FromMinutes(15);

    private static readonly HttpClient Http = CreateClient();

    private readonly IdleLock idleLock;
    private readonly DispatcherTimer choreTimer;
    private bool isOpenedByRecoveryCode;
    private bool isClosed;
    private bool hasLeft;

    public Workspace(IPlatform platform, Files files, SecretClipboard clipboard)
    {
        this.Platform = platform;
        this.Activity = new Activity(platform.TouchText);
        this.Files = files;
        this.Clipboard = clipboard;
        this.Settings = new SettingsFile(platform.DataFolder);
        this.Place = new VaultPlace(Path.Combine(platform.DataFolder, "vault"), platform.Protection, TimeProvider.System);
        this.SecurityKey = platform.CreateSecurityKey(this.Dialogs);
        this.idleLock = new IdleLock(() => this.Patience, this.LockOrStop);
        this.choreTimer = new DispatcherTimer(ChoreInterval, DispatcherPriority.Background, (_, _) => this.DoChores());
        this.Updates = new UpdateDesk(this);
        this.Tunnels = new TunnelDesk(this, Http);
        platform.Left += (_, _) => this.NoteLeaving();
        this.Activity.PropertyChanged += (_, _) => this.LockIfUserLeftMeanwhile();
    }

    public event EventHandler? VaultChanged;

    public event EventHandler? SettingsChanged;

    public IPlatform Platform { get; }

    public Files Files { get; }

    public SecretClipboard Clipboard { get; }

    public SettingsFile Settings { get; }

    public VaultPlace Place { get; }

    public Navigator Navigator { get; } = new();

    public Dialogs Dialogs { get; } = new();

    public Activity Activity { get; }

    public UpdateDesk Updates { get; }

    public TunnelDesk Tunnels { get; }

    public VaultDoor? Door { get; private set; }

    public SyncHub? Sync { get; private set; }

    public OpenVault Open => this.Door?.Open ?? throw new InvalidOperationException("The vault is locked.");

    public bool IsOpen => this.Door?.Open is not null;

    public bool IsBackupFailing { get; private set; }

    internal ISecurityKey SecurityKey { get; }

    // Linking waits for another device without a touch on this one.
    internal TimeSpan Patience => (this.Activity.IsBusy, this.hasLeft) switch
    {
        (_, true) => PatienceAfterLeaving,
        (true, _) => LinkOffer.Lifetime,
        _ => this.Navigator.Current?.Patience ?? TimeSpan.FromMinutes(this.Settings.Current.LockAfterMinutes),
    };

    private bool IsWaiting => this.Navigator.Current?.IsWaiting == true;

    public void Start()
    {
        this.choreTimer.Start();
        _ = this.Updates.LookIfDueAsync();
        _ = this.Tunnels.LookIfDueAsync();
        if (!Vault.ExistsIn(this.Place))
        {
            this.Navigator.Start(new WelcomePage(this));
            return;
        }

        this.Use(Vault.Load(this.Place));
        this.Navigator.Start(new LockedPage(this));
    }

    // From here on the vault syncs and backs itself up, also while it is locked.
    public void Use(Vault vault)
    {
        this.Door = new VaultDoor(vault, this.SecurityKey);
        vault.Erased += (_, _) => Dispatcher.UIThread.Post(() => _ = this.LetGoAsync(vault));
        this.OnPropertyChanged(nameof(this.Door));
        this.StartSync(vault);
    }

    public async Task RenewSyncAsync()
    {
        if (this.Door is not null && this.Sync is { } old)
        {
            this.Sync = null;
            await old.DisposeAsync();
            this.StartSync(this.Door.Vault);
        }
    }

    public async Task UnlockAsync()
    {
        if (await this.Activity.TouchAsync(async cancellation => await this.Door!.UnlockAsync(cancellation)) && this.IsOpen)
        {
            this.Enter(isByRecoveryCode: false);
        }
    }

    public async Task UnlockAsync(string recoveryCode)
    {
        var isDone = await this.Activity.RunAsync("busy.open", async cancellation =>
            this.Door!.Enter(await this.Door.Vault.UnlockAsync(new RecoveryCodeOpener(recoveryCode), cancellation)));
        if (isDone && this.IsOpen)
        {
            this.Enter(isByRecoveryCode: true);
        }
    }

    public void Enter(bool isByRecoveryCode)
    {
        this.isOpenedByRecoveryCode = isByRecoveryCode;
        this.idleLock.NoteActivity();
        this.OnPropertyChanged(nameof(this.IsOpen));
        this.Navigator.Start(new OverviewPage(this));
        _ = this.BackUpIfDueAsync();
    }

    public void Lock()
    {
        if (!this.IsOpen)
        {
            return;
        }

        this.Dialogs.CloseAll();
        this.Door!.Lock();
        this.OnPropertyChanged(nameof(this.IsOpen));
        this.Navigator.Start(new LockedPage(this));
    }

    public void ChangeSettings(Func<AppSettings, AppSettings> change)
    {
        this.Settings.Change(change);
        this.SettingsChanged?.Invoke(this, EventArgs.Empty);
    }

    public void NoteActivity()
    {
        this.hasLeft = false;
        this.idleLock.NoteActivity();
    }

    // Every change goes through here, so linked devices hear about it at once.
    public void Change(Action<OpenVault> change)
    {
        change(this.Open);
        this.Sync?.NoteChange();
        this.Navigator.Current?.Refresh();
        this.VaultChanged?.Invoke(this, EventArgs.Empty);
    }

    public Task<bool> AskAsync(Question question) => this.Dialogs.AskAsync(question, CancellationToken.None);

    // False if the page is gone afterwards, for example because the vault locked itself meanwhile.
    public async Task<bool> AskForNetworkAsync(bool isEssential = true)
    {
        var page = this.Navigator.Current;
        if (!await this.Platform.AskForNetworkAsync() && isEssential && this.Navigator.Current == page)
        {
            await this.AskAsync(new Question { Title = Texts.Get("network.refused"), Message = Texts.Get("network.refusedHelp"), Refuse = string.Empty });
        }

        return this.Navigator.Current == page;
    }

    // First the question, then the YubiKey, then the deed.
    public async Task<bool> ConfirmAsync(Question question, Func<Confirmation, CancellationToken, Task> action)
    {
        if (!await this.AskAsync(question) || await this.ChooseOpenerAsync() is not { } opener)
        {
            return false;
        }

        var isDone = await this.Activity.TouchAsync(async cancellation =>
            await action(await this.Open.ConfirmAsync(opener, cancellation), cancellation));
        if (isDone && this.IsOpen)
        {
            this.Change(_ => { });
        }

        return isDone;
    }

    public Task<bool> ConfirmAsync(Question question, Action<Confirmation> action) =>
        this.ConfirmAsync(question, (confirmation, _) =>
        {
            action(confirmation);
            return Task.CompletedTask;
        });

    public void TrustYubiKeyAgain() => this.isOpenedByRecoveryCode = false;

    public async Task BackUpIfDueAsync()
    {
        if (this.Settings.Current.BackupFolder is null || this.Door is null)
        {
            return;
        }

        try
        {
            await this.BackUpAsync(keeper => keeper.BackUpIfDueAsync(CancellationToken.None));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or BackupDamagedException)
        {
            this.Activity.Warn(Texts.Get("backup.failed"));
        }
    }

    public async Task BackUpAsync(Func<BackupKeeper, Task> backUp)
    {
        var isDone = false;
        try
        {
            await backUp(await this.OpenBackupsAsync() ?? throw new IOException(this.Settings.Current.BackupFolderName));
            this.Settings.Change(settings => settings with { BackedUpAt = TimeProvider.System.GetUtcNow() });
            isDone = true;
        }
        finally
        {
            this.NoteBackup(isFailing: !isDone);
        }
    }

    public async Task<BackupKeeper?> OpenBackupsAsync() =>
        this.Settings.Current.BackupFolder is { } bookmark && await this.Files.OpenFolderAsync(bookmark) is { } folder
            ? new BackupKeeper(this.Door!.Vault, folder)
            : null;

    public async ValueTask DisposeAsync()
    {
        this.isClosed = true;
        this.Navigator.Current?.Leave();
        this.idleLock.Dispose();
        this.choreTimer.Stop();
        this.Door?.Dispose();
        if (this.Sync is not null)
        {
            await this.Sync.DisposeAsync();
        }
    }

    // GitHub refuses clients that do not say who they are.
    private static HttpClient CreateClient()
    {
        var client = new HttpClient();
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Hinkelstein");
        return client;
    }

    // Whoever has lost every YubiKey has only the recovery code to confirm with.
    private async Task<IVaultOpener?> ChooseOpenerAsync()
    {
        if (!this.isOpenedByRecoveryCode)
        {
            return new YubiKeyOpener(this.SecurityKey);
        }

        var question = new Question { Title = Texts.Get("recovery.confirm"), InputLabel = Texts.Get("recovery.code") };
        return await this.AskAsync(question) ? new RecoveryCodeOpener(question.Input) : null;
    }

    private void StartSync(Vault vault)
    {
        try
        {
            this.Sync = new SyncHub(vault, AppVersion.Installed);
            this.Sync.Synced += (_, synced) => Dispatcher.UIThread.Post(() => this.Receive(synced.Result.HasNews));
            this.Sync.CopyErased += (_, erased) => Dispatcher.UIThread.Post(() => this.TellErased(erased.Result.DeviceName));
            this.Sync.PresenceChanged += (_, _) => Dispatcher.UIThread.Post(() => this.Receive(hasNews: false));
            this.Sync.Start();
        }
        catch (System.Net.Sockets.SocketException)
        {
            this.Activity.Warn(Texts.Get("problem.sync"));
        }
    }

    // Another device removed this one, and the files are gone already.
    private async Task LetGoAsync(Vault vault)
    {
        if (this.isClosed || this.Door?.Vault != vault)
        {
            return;
        }

        this.Dialogs.CloseAll();
        this.Activity.Cancel();
        this.Door.Dispose();
        this.Door = null;
        this.OnPropertyChanged(nameof(this.Door));
        this.OnPropertyChanged(nameof(this.IsOpen));
        this.Navigator.Start(new WelcomePage(this));
        if (this.Sync is { } sync)
        {
            this.Sync = null;
            await sync.DisposeAsync();
        }

        vault.Dispose();
        try
        {
            Vault.DeleteFrom(this.Place);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Only databases without keys are left.
        }

        await this.AskAsync(new Question { Title = Texts.Get("device.wasRemoved"), Message = Texts.Get("device.wasRemovedHelp"), Refuse = string.Empty });
    }

    private void TellErased(string device)
    {
        if (this.IsOpen)
        {
            this.Open.Refresh();
            this.Navigator.Current?.Refresh();
        }

        this.Activity.Tell(Texts.Format("device.erased", device));
    }

    private void Receive(bool hasNews)
    {
        if (this.isClosed)
        {
            return;
        }

        if (hasNews && this.IsOpen)
        {
            if (this.Open.IsOutdated)
            {
                this.Lock();
                this.Activity.Tell(Texts.Get("locked.keysChanged"));
                return;
            }

            this.Open.Refresh();
            this.VaultChanged?.Invoke(this, EventArgs.Empty);
            this.Navigator.Current?.Refresh();
        }

        this.Navigator.Current?.NotePresence();
    }

    private void NoteBackup(bool isFailing)
    {
        var isNews = this.IsBackupFailing != isFailing;
        this.IsBackupFailing = isFailing;
        if (isNews && this.IsOpen)
        {
            this.Navigator.Current?.Refresh();
        }
    }

    private void DoChores()
    {
        _ = this.BackUpIfDueAsync();
        _ = this.Updates.LookIfDueAsync();
        _ = this.Tunnels.LookIfDueAsync();
    }

    private void NoteLeaving()
    {
        this.idleLock.NoteActivity();
        this.hasLeft = true;
        if (!this.IsWaiting)
        {
            this.LockWhenUnattended();
        }
    }

    // An unfinished question or request must not keep the vault open for whoever comes by.
    private void LockOrStop()
    {
        if (this.Activity.IsBusy && !this.Files.IsPicking)
        {
            this.Dialogs.CloseAll();
            this.Activity.Cancel();
        }

        this.LockWhenUnattended();
    }

    private void LockIfUserLeftMeanwhile()
    {
        if (this.Platform.IsAway && !this.IsWaiting)
        {
            this.LockWhenUnattended();
        }
    }

    private void LockWhenUnattended()
    {
        if (!this.Files.IsPicking && !this.Activity.IsBusy)
        {
            this.Lock();
        }
    }
}
