using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hinkelstein.App.Frame;
using Hinkelstein.Core.Foundation.Records;
using Hinkelstein.Core.Passwords;

namespace Hinkelstein.App.Entries;

// Entries that were changed in two places at the same time, and the choice between their versions.
public sealed partial class ConflictList(Workspace workspace) : ObservableObject
{
    private readonly Dictionary<(string Entry, string Field, Stamp Stamp), string?> opened = [];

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

    public void Forget()
    {
        this.opened.Clear();
        this.Cards = [];
    }

    private ConflictCard Describe(Database database, Entry entry, string title)
    {
        var mine = workspace.Open.Devices.Mine.Append(workspace.Open.Devices.ThisDevice).ToDictionary(device => device.Id, device => device.Name);
        return new ConflictCard(title, database.Id, entry.Id, [.. from conflict in entry.Conflicts
                                                                  from version in conflict.Versions
                                                                  let who = mine.GetValueOrDefault(version.Stamp.Device) ?? database.NameOf(version.Author)
                                                                  select new ConflictRow(conflict.Field, entry.Kind, version, who, entry.UseOnly) { Opened = this.opened.GetValueOrDefault((entry.Id, conflict.Field, version.Stamp)) }]);
    }

    [RelayCommand]
    private async Task RevealAsync(ConflictRow row)
    {
        var card = this.CardOf(row);
        if (!row.IsWithheld || await this.OpenAsync(card))
        {
            // Opening has refreshed the page, so the row on the screen may be a new one.
            var shown = this.Cards.Where(shown => shown.EntryId == card.EntryId).SelectMany(shown => shown.Rows).FirstOrDefault(row.IsSameAs);
            shown?.IsRevealed = !shown.IsRevealed;
        }
    }

    [RelayCommand]
    private Task KeepAsync(ConflictRow row)
    {
        var card = this.CardOf(row);
        return workspace.ChangeAsync(vault => vault.Databases.Find(card.DatabaseId)!.ResolveConflict(card.EntryId, row.Field, row.Stamp));
    }

    private async Task<bool> OpenAsync(ConflictCard card)
    {
        if (await new EntryDoor(workspace).OpenAsync(card.DatabaseId, card.EntryId, UseKind.Revealed) is not { } entry)
        {
            return false;
        }

        foreach (var (field, version) in entry.Conflicts.SelectMany(conflict => conflict.Versions.Select(version => (conflict.Field, version))))
        {
            this.opened[(entry.Id, field, version.Stamp)] = version.Value;
        }

        foreach (var row in this.Cards.Where(shown => shown.EntryId == entry.Id).SelectMany(shown => shown.Rows))
        {
            row.Opened = this.opened.GetValueOrDefault((entry.Id, row.Field, row.Stamp));
        }

        return true;
    }

    private ConflictCard CardOf(ConflictRow row) => this.Cards.First(card => card.Rows.Contains(row));
}
