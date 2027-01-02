using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hinkelstein.App.Entries;
using Hinkelstein.App.Foundation;
using Hinkelstein.App.Frame;
using Hinkelstein.Core.Passwords;

namespace Hinkelstein.App.Databases;

public sealed partial class DatabasePage(Workspace workspace, string id) : Page
{
    public override string Title => this.Database?.Name ?? string.Empty;

    [ObservableProperty]
    public partial IReadOnlyList<GroupChip> Groups { get; private set; } = [];

    [ObservableProperty]
    public partial string? Group { get; set; }

    [ObservableProperty]
    public partial string Search { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    public partial IReadOnlyList<EntrySection> Sections { get; private set; } = [];

    [ObservableProperty]
    public partial int PasswordsToChange { get; private set; }

    public bool IsEmpty => this.Sections.Count == 0;

    public bool HasGroups => this.Groups.Count > 0;

    public bool HasPasswordsToChange => this.PasswordsToChange > 0;

    public string PasswordsToChangeText => Texts.Format("database.toChange", this.PasswordsToChange);

    private Database? Database => workspace.Open.Databases.Find(id);

    public override void Refresh()
    {
        if (this.Database is null)
        {
            workspace.Navigator.Start(new OverviewPage(workspace));
            return;
        }

        this.PasswordsToChange = workspace.Open.Sharing.PasswordsToChange(id).Count;
        this.Find();
        this.OnPropertyChanged(string.Empty);
    }

    [RelayCommand]
    private void OpenSettings() => workspace.Navigator.Go(new DatabaseSettingsPage(workspace, id));

    [RelayCommand]
    private void Add() => workspace.Navigator.Go(new EntryEditorPage(workspace, id, entry: null, this.Group ?? string.Empty));

    [RelayCommand]
    private void ChooseGroup(GroupChip chip) => this.Group = chip.IsChosen ? null : chip.Name;

    partial void OnSearchChanged(string value) => this.Find();

    partial void OnGroupChanged(string? value) => this.Find();

    private void Find()
    {
        this.Groups = [.. (this.Database?.Groups ?? []).Select(group => new GroupChip(group, group == this.Group))];
        var found = (this.Database?.Entries ?? [])
            .Where(entry => this.Group is null || entry.Group == this.Group)
            .Select(entry => new EntryItem(this.Database!, entry, ShowsDatabase: false))
            .Where(item => item.Matches(this.Search))
            .ToLookup(item => item.Entry.Group);
        this.Sections = [.. this.Groups.Select(chip => chip.Name).Append(string.Empty).Where(found.Contains).Select(group => this.CreateSection(group, found[group]))];
    }

    private EntrySection CreateSection(string group, IEnumerable<EntryItem> items)
    {
        var entries = new EntryList(workspace);
        entries.Show(items);
        return new EntrySection(this.NameOf(group), entries);
    }

    private string NameOf(string group) => group switch
    {
        _ when !this.HasGroups || this.Group is not null => string.Empty,
        "" => Texts.Get("database.noGroup"),
        _ => group,
    };
}
