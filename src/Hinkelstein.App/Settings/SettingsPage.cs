using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hinkelstein.App.Devices;
using Hinkelstein.App.Foundation;
using Hinkelstein.App.Frame;

namespace Hinkelstein.App.Settings;

public sealed partial class SettingsPage : Page
{
    private readonly Workspace workspace;

    public SettingsPage(Workspace workspace)
    {
        this.workspace = workspace;
        var settings = workspace.Settings.Current;
        this.UserName = workspace.Open.Profile.UserName;
        this.Theme = this.Themes.First(option => Equals(option.Value, settings.Theme));
        this.Language = this.Languages.First(option => Equals(option.Value, settings.Language));
        this.LockTime = this.LockTimes.FirstOrDefault(option => Equals(option.Value, settings.LockAfterMinutes)) ?? this.LockTimes[0];
        this.AnswersPrograms = settings.AnswersPrograms;
        this.AnswersSsh = settings.AnswersSsh;
        this.AnswersSigning = settings.AnswersSigning;
        this.LooksForUpdates = settings.LooksForUpdates;
    }

    public override string Title => Texts.Get("settings.title");

    public string ShortId => Texts.Format("settings.shortId", this.workspace.Open.Profile.ShortId);

    public IReadOnlyList<Option> Themes { get; } = [.. Enum.GetValues<AppTheme>().Select(theme => new Option(Texts.Get($"theme.{theme}"), theme))];

    public IReadOnlyList<Option> Languages { get; } =
        [new Option(Texts.Get("settings.systemLanguage"), null), .. Texts.Languages.Select(language => new Option(language.Value, language.Key))];

    public IReadOnlyList<Option> LockTimes { get; } = [.. new[] { 1, 2, 5 }.Select(minutes => new Option(Texts.Format("settings.minutes", minutes), minutes))];

    public string LockTimeText => Texts.Get(this.workspace.Platform.NoticesScreenLock ? "settings.hideAfter" : "settings.lockAfter");

    public string LockTimeHelp => Texts.Get(this.workspace.Platform.NoticesScreenLock ? "settings.hideHelp" : "settings.lockHelp");

    public bool HasShell => this.workspace.Platform.HasShell;

    public bool CanFill => this.workspace.Platform.CanFill;

    public bool CanUseTunnels => TunnelDesk.IsPossibleHere;

    public TunnelDesk Tunnels => this.workspace.Tunnels;

    public bool CanUpdate => this.workspace.Platform.Updater.CanUpdate;

    public string Version => AppVersion.Installed;

    public string BackupFolder => this.workspace.Settings.Current.BackupFolderName ?? Texts.Get("backup.none");

    public bool HasBackupFolder => this.workspace.Settings.Current.BackupFolder is not null;

    public string TransferFolder => this.workspace.Settings.Current.TransferFolderName ?? Texts.Get("backup.none");

    public bool HasTransferFolder => this.workspace.Settings.Current.TransferFolder is not null;

    [ObservableProperty]
    public partial string LastBackup { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string UserName { get; set; }

    [ObservableProperty]
    public partial Option Theme { get; set; }

    [ObservableProperty]
    public partial Option Language { get; set; }

    [ObservableProperty]
    public partial Option LockTime { get; set; }

    [ObservableProperty]
    public partial bool AnswersPrograms { get; set; }

    [ObservableProperty]
    public partial bool AnswersSsh { get; set; }

    [ObservableProperty]
    public partial bool AnswersSigning { get; set; }

    [ObservableProperty]
    public partial bool LooksForUpdates { get; set; }

    public override void Refresh()
    {
        _ = this.ShowLastBackupAsync();
        _ = this.Tunnels.FindAsync(CancellationToken.None);
    }

    [RelayCommand]
    private async Task SaveUserNameAsync()
    {
        if (this.UserName.Trim() != this.workspace.Open.Profile.UserName && await this.workspace.ChangeAsync(vault => vault.Profile.Rename(this.UserName)))
        {
            this.workspace.Activity.Tell(Texts.Get("saved"));
        }
    }

    [RelayCommand]
    private void ChooseForFilling() => this.workspace.Platform.ChooseForFilling();

    [RelayCommand]
    private Task ChooseBackupFolderAsync() => this.workspace.Activity.RunAsync("busy.backup", async _ =>
    {
        if (await this.workspace.Files.ChooseFolderAsync(Texts.Get("backup.choose")) is var (bookmark, name))
        {
            this.workspace.Settings.Change(settings => settings with { BackupFolder = bookmark, BackupFolderName = name });
            this.OnPropertyChanged(nameof(this.BackupFolder));
            this.OnPropertyChanged(nameof(this.HasBackupFolder));
            await this.BackUpAsync(CancellationToken.None);
        }
    });

    [RelayCommand]
    private Task BackUpNowAsync() => this.workspace.Activity.RunAsync("busy.backup", this.BackUpAsync);

    [RelayCommand]
    private Task ChooseTransferFolderAsync() => this.workspace.Activity.RunAsync("busy.open", async _ =>
    {
        if (await this.workspace.Files.ChooseFolderAsync(Texts.Get("transfer.title")) is var (bookmark, name))
        {
            this.UseTransferFolder(bookmark, name);
        }
    });

    [RelayCommand]
    private void ForgetTransferFolder() => this.UseTransferFolder(null, null);

    [RelayCommand]
    private Task UpdateAsync() => this.workspace.Updates.InstallAsync();

    partial void OnThemeChanged(Option value) => this.Save(settings => settings with { Theme = (AppTheme)value.Value! });

    partial void OnLanguageChanged(Option value) => this.Save(settings => settings with { Language = (string?)value.Value });

    partial void OnLockTimeChanged(Option value) => this.Save(settings => settings with { LockAfterMinutes = (int)value.Value! });

    partial void OnAnswersProgramsChanged(bool value) => this.Save(settings => settings with { AnswersPrograms = value });

    partial void OnAnswersSshChanged(bool value) => this.Save(settings => settings with { AnswersSsh = value });

    partial void OnAnswersSigningChanged(bool value) => this.Save(settings => settings with { AnswersSigning = value });

    partial void OnLooksForUpdatesChanged(bool value) => this.Save(settings => settings with { LooksForUpdates = value });

    private void Save(Func<AppSettings, AppSettings> change)
    {
        if (change(this.workspace.Settings.Current) != this.workspace.Settings.Current)
        {
            this.workspace.ChangeSettings(change);
        }
    }

    private void UseTransferFolder(string? bookmark, string? name)
    {
        this.workspace.Settings.Change(settings => settings with { TransferFolder = bookmark, TransferFolderName = name });
        this.OnPropertyChanged(nameof(this.TransferFolder));
        this.OnPropertyChanged(nameof(this.HasTransferFolder));
    }

    private async Task BackUpAsync(CancellationToken cancellation)
    {
        await this.workspace.BackUpAsync(keeper => keeper.BackUpAsync(cancellation));
        this.workspace.Activity.Tell(Texts.Get("backup.done"));
        await this.ShowLastBackupAsync();
    }

    private async Task ShowLastBackupAsync()
    {
        try
        {
            var last = await this.workspace.OpenBackupsAsync() is { } keeper ? await keeper.LastBackupAsync(CancellationToken.None) : null;
            this.LastBackup = Texts.Format("backup.last", Texts.Ago(last));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            this.LastBackup = Texts.Get("backup.failed");
        }
    }
}
