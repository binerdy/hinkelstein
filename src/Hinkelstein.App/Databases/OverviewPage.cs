using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hinkelstein.App.Entries;
using Hinkelstein.App.Foundation;
using Hinkelstein.App.Frame;
using Hinkelstein.App.SecurityKeys;
using Hinkelstein.App.Welcome;

namespace Hinkelstein.App.Databases;

public sealed partial class OverviewPage(Workspace workspace) : Page
{
    private const int ShownResults = 30;

    public override string Title => Texts.Get("overview.title");

    [ObservableProperty]
    public partial IReadOnlyList<DatabaseCard> Databases { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSearching))]
    public partial string Search { get; set; } = string.Empty;

    [ObservableProperty]
    public partial IReadOnlyList<EntryItem> Results { get; private set; } = [];

    [ObservableProperty]
    public partial bool HasTooFewKeys { get; private set; }

    [ObservableProperty]
    public partial bool IsRecoveryCodeMissing { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDamage))]
    public partial string Damage { get; private set; } = string.Empty;

    public bool HasDamage => this.Damage.Length > 0;

    public bool IsSearching => this.Search.Trim().Length > 0;

    public override void Refresh()
    {
        this.Databases = [.. workspace.Open.Databases.All.Select(database => new DatabaseCard(database, workspace.Open))];
        this.HasTooFewKeys = workspace.Open.Keys.HasTooFewKeys;
        this.IsRecoveryCodeMissing = workspace.Settings.Current.IsRecoveryCodeMissing;
        this.Damage = workspace.Open.Databases.DamagedCount is var count and > 0 ? Texts.Format("overview.damaged", count) : string.Empty;
        this.FindResults();
    }

    [RelayCommand]
    private void OpenDatabase(DatabaseCard card) => workspace.Navigator.Go(new DatabasePage(workspace, card.Database.Id));

    [RelayCommand]
    private void OpenEntry(EntryItem item) => workspace.Navigator.Go(new EntryPage(workspace, item.Database.Id, item.Entry.Id));

    [RelayCommand]
    private void OpenKeys() => workspace.Navigator.Go(new SecurityKeysPage(workspace));

    [RelayCommand]
    private Task ReplaceRecoveryCodeAsync() => new RecoveryCodeDesk(workspace).ReplaceAsync();

    [RelayCommand]
    private async Task AddAsync()
    {
        var question = new Question { Title = Texts.Get("overview.add"), InputLabel = Texts.Get("name"), Accept = Texts.Get("create") };
        if (await workspace.AskAsync(question) && question.Input.Trim().Length > 0)
        {
            workspace.Change(vault => vault.Databases.Create(question.Input));
        }
    }

    [RelayCommand]
    private Task ImportAsync() => new ImportDesk(workspace).ImportAsync();

    partial void OnSearchChanged(string value) => this.FindResults();

    private void FindResults() =>
        this.Results = this.IsSearching
            ? [.. workspace.Open.Databases.All
                .SelectMany(database => database.Entries.Select(entry => new EntryItem(database, entry, ShowsDatabase: true)))
                .Where(item => item.Matches(this.Search))
                .Take(ShownResults)]
            : [];
}
