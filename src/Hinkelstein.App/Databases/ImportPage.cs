using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hinkelstein.App.Foundation;
using Hinkelstein.App.Frame;
using Hinkelstein.Core.Importing;

namespace Hinkelstein.App.Databases;

// Shows what was found, so the user decides what comes into the vault.
public sealed partial class ImportPage : Page
{
    private readonly Workspace workspace;
    private readonly ImportSource source;
    private readonly IReadOnlyList<ImportOption> options;
    private bool isChoosingMany;

    internal ImportPage(Workspace workspace, ImportSource source)
    {
        this.workspace = workspace;
        this.source = source;
        this.options = [.. source.Candidates.Select(candidate => new ImportOption(candidate, this.NoteChoice))];
        this.Visible = this.options;
        this.Targets =
        [
            new ImportTarget(Texts.Format("import.newDatabase", source.Name), null),
            .. workspace.Open.Databases.All.Select(database => new ImportTarget(database.Name, database.Id)),
        ];
        this.Target = this.Targets[0];
    }

    public override string Title => Texts.Get("overview.import");

    public string Found => Texts.Format("import.choose", this.options.Count);

    public IReadOnlyList<ImportTarget> Targets { get; }

    [ObservableProperty]
    public partial ImportTarget Target { get; set; }

    [ObservableProperty]
    public partial string Search { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AreAllChosen))]
    public partial IReadOnlyList<ImportOption> Visible { get; private set; }

    // Null while only some of the visible entries are chosen.
    public bool? AreAllChosen
    {
        get
        {
            var hasChosen = this.Visible.Any(option => option.IsChosen);
            var hasOthers = this.Visible.Any(option => !option.IsChosen);
            return hasChosen && hasOthers ? null : hasChosen;
        }

        set
        {
            this.ChooseVisible(value == true);
        }
    }

    public string ImportText => Texts.Format("import.do", this.options.Count(option => option.IsChosen));

    // The passwords of the file are readable here.
    public override void Forget() => this.workspace.Navigator.Back();

    [RelayCommand]
    private async Task ImportAsync()
    {
        IReadOnlyList<ImportOption> chosen = [.. this.options.Where(option => option.IsChosen)];
        if (chosen.Count == 0)
        {
            this.workspace.Activity.Warn(Texts.Get("import.nothing"));
            return;
        }

        var entries = new List<ImportedEntry>();
        var skipped = new List<SkippedItem>();
        var isRead = await this.workspace.Activity.RunAsync("busy.import", async cancellation =>
        {
            foreach (var option in chosen)
            {
                if (await option.Candidate.ReadAsync(cancellation) is { } entry)
                {
                    entries.Add(entry);
                    skipped.AddRange(entry.LeftOut.Select(reason => new SkippedItem(option.Title, reason)));
                }
                else
                {
                    skipped.Add(new SkippedItem(option.Title, SkipReason.OtherKey));
                }
            }
        });
        if (isRead && this.workspace.Navigator.Current == this)
        {
            await this.FinishAsync(entries, [.. skipped, .. this.source.Unsupported]);
        }
    }

    partial void OnSearchChanged(string value) => this.Visible = [.. this.options.Where(option => option.Matches(value))];

    private async Task FinishAsync(List<ImportedEntry> entries, IReadOnlyList<SkippedItem> skipped)
    {
        if (entries.Count > 0)
        {
            var isImported = await this.workspace.ChangeAsync(vault =>
            {
                var database = (this.Target.Id is { } id ? vault.Databases.Find(id) : null) ?? vault.Databases.Create(this.source.Name);
                foreach (var entry in entries)
                {
                    entry.AddTo(database);
                }
            });
            if (!isImported)
            {
                return;
            }

            this.workspace.Navigator.Back();
        }

        await this.workspace.AskAsync(new Question { Title = Texts.Format("import.done", entries.Count), Message = this.Describe(skipped), Refuse = string.Empty });
    }

    private string Describe(IReadOnlyList<SkippedItem> skipped)
    {
        var lines = skipped.Select(item => $"• {item.Title}: {Texts.Get($"import.skipped.{item.Reason}")}");
        var details = skipped.Count > 0 ? $"{Texts.Get("import.skipped")}\n{string.Join('\n', lines)}\n\n" : string.Empty;
        return details + this.source.Farewell;
    }

    private void ChooseVisible(bool isChosen)
    {
        this.isChoosingMany = true;
        foreach (var option in this.Visible)
        {
            option.IsChosen = isChosen;
        }

        this.isChoosingMany = false;
        this.NoteChoice();
    }

    private void NoteChoice()
    {
        if (!this.isChoosingMany)
        {
            this.OnPropertyChanged(nameof(this.AreAllChosen));
            this.OnPropertyChanged(nameof(this.ImportText));
        }
    }
}
