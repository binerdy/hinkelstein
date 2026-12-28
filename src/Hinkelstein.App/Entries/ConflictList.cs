using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hinkelstein.App.Frame;
using Hinkelstein.Core.Passwords;

namespace Hinkelstein.App.Entries;

// Entries that were changed in two places at the same time, and the choice between their versions.
public sealed partial class ConflictList(Workspace workspace) : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAny))]
    public partial IReadOnlyList<ConflictCard> Cards { get; private set; } = [];

    public bool IsAny => this.Cards.Count > 0;

    public void Show(Database database, Entry entry) => this.Cards = entry.Conflicts.Count > 0 ? [this.Describe(database, entry, string.Empty)] : [];

    public void ShowAll() =>
        this.Cards =
        [
            .. from database in workspace.Open.Databases.All
               from entry in database.Entries
               where entry.Conflicts.Count > 0
               select this.Describe(database, entry, $"{new EntryItem(database, entry, ShowsDatabase: true).Title} · {database.Name}"),
        ];

    private ConflictCard Describe(Database database, Entry entry, string title)
    {
        var mine = workspace.Open.Devices.Mine.Append(workspace.Open.Devices.ThisDevice).ToDictionary(device => device.Id, device => device.Name);
        return new ConflictCard(title, database.Id, entry.Id, [.. from conflict in entry.Conflicts
                                                                  from version in conflict.Versions
                                                                  let who = mine.GetValueOrDefault(version.Stamp.Device) ?? database.NameOf(version.Author)
                                                                  select new ConflictRow(conflict.Field, version, who, entry.UseOnly)]);
    }

    [RelayCommand]
    private void Keep(ConflictRow row)
    {
        var card = this.Cards.First(card => card.Rows.Contains(row));
        workspace.Change(vault => vault.Databases.Find(card.DatabaseId)!.ResolveConflict(card.EntryId, row.Field, row.Version.Value));
    }
}
