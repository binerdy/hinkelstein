using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hinkelstein.App.Entries;
using Hinkelstein.App.Foundation;
using Hinkelstein.App.Frame;
using Hinkelstein.App.SecurityKeys;
using Hinkelstein.App.Settings;
using Hinkelstein.App.Welcome;

namespace Hinkelstein.App.Databases;

public sealed partial class OverviewPage(Workspace workspace) : Page
{
    private const int ShownResults = 30;
    private static readonly TimeSpan OldBackup = TimeSpan.FromDays(7);

    public override string Title => Texts.Get("overview.title");

    [ObservableProperty]
    public partial IReadOnlyList<DatabaseCard> Databases { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSearching))]
    public partial string Search { get; set; } = string.Empty;

    public EntryList Results { get; } = new(workspace);

    public EntryList Expiring { get; } = new(workspace);

    [ObservableProperty]
    public partial bool HasTooFewKeys { get; private set; }

    [ObservableProperty]
    public partial bool IsRecoveryCodeMissing { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDamage))]
    public partial string Damage { get; private set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasBackupReminder))]
    public partial string BackupReminder { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsNetworkClosed { get; private set; }

    public bool HasBackupReminder => this.BackupReminder.Length > 0;

    public bool HasDamage => this.Damage.Length > 0;

    public bool IsSearching => this.Search.Trim().Length > 0;

    public override void Refresh()
    {
        this.Databases = [.. workspace.Open.Databases.All.Select(database => new DatabaseCard(database, workspace.Open))];
        this.HasTooFewKeys = workspace.Open.Keys.HasTooFewKeys;
        this.IsRecoveryCodeMissing = workspace.Settings.Current.IsRecoveryCodeMissing;
        this.Damage = workspace.Open.Databases.DamagedCount is var count and > 0 ? Texts.Format("overview.damaged", count) : string.Empty;
        this.BackupReminder = this.RemindOfBackup();
        this.NotePresence();
        this.Expiring.Show(this.AllEntries().Where(item => item.Warning.Length > 0).Select(item => item with { ShowsDatabase = false }));
        this.FindResults();
    }

    public override void NotePresence() =>
        this.IsNetworkClosed = !workspace.Platform.MayReachNetwork && workspace.Door?.Vault.Links.Count > 0;

    [RelayCommand]
    private void OpenDatabase(DatabaseCard card) => workspace.Navigator.Go(new DatabasePage(workspace, card.Database.Id));

    [RelayCommand]
    private void OpenKeys() => workspace.Navigator.Go(new SecurityKeysPage(workspace));

    [RelayCommand]
    private void OpenSettings() => workspace.Navigator.Go(new SettingsPage(workspace));

    [RelayCommand]
    private async Task AllowNetworkAsync()
    {
        await workspace.AskForNetworkAsync();
        this.NotePresence();
    }

    [RelayCommand]
    private Task ReplaceRecoveryCodeAsync() => new RecoveryCodeDesk(workspace).ReplaceAsync();

    [RelayCommand]
    private async Task AddAsync()
    {
        var question = new Question { Title = Texts.Get("overview.add"), InputLabel = Texts.Get("name"), Accept = Texts.Get("create") };
        if (await workspace.AskAsync(question) && question.Input.Trim().Length > 0)
        {
            await workspace.ChangeAsync(vault => vault.Databases.Create(question.Input));
        }
    }

    [RelayCommand]
    private Task ImportAsync() => new ImportDesk(workspace).ImportAsync();

    [RelayCommand]
    private void Export() => workspace.Navigator.Go(new ExportPage(workspace, [.. workspace.Open.Databases.All.Select(database => database.Id)]));

    partial void OnSearchChanged(string value) => this.FindResults();

    private void FindResults() =>
        this.Results.Show(this.IsSearching
            ? [.. this.AllEntries()
                .Where(item => item.Matches(this.Search))
                .Take(ShownResults)]
            : []);

    private IEnumerable<EntryItem> AllEntries() =>
        workspace.Open.Databases.All.SelectMany(database => database.Entries.Select(entry => new EntryItem(database, entry, ShowsDatabase: true)));

    private string RemindOfBackup()
    {
        var settings = workspace.Settings.Current;
        if (settings.BackupFolder is null)
        {
            // A phone can rely on the computer it syncs with.
            var isBackedUpElsewhere = !workspace.Platform.HasShell && workspace.Open.Devices.Mine.Count > 0;
            var hasEntries = workspace.Open.Databases.All.Any(database => database.Entries.Count > 0);
            return hasEntries && !isBackedUpElsewhere ? Texts.Get("backup.missing") : string.Empty;
        }

        var isOld = settings.BackedUpAt is not { } last || TimeProvider.System.GetUtcNow() - last > OldBackup;
        return workspace.IsBackupFailing && isOld ? Texts.Format("backup.old", Texts.Ago(settings.BackedUpAt)) : string.Empty;
    }
}
