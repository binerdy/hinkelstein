using CommunityToolkit.Mvvm.Input;
using Hinkelstein.App.Devices;
using Hinkelstein.App.Foundation;
using Hinkelstein.App.Frame;
using Hinkelstein.Core.Backups;

namespace Hinkelstein.App.Databases;

public sealed partial class ExportPage(Workspace workspace, IReadOnlyList<string> chosen) : Page
{
    public override string Title => Texts.Get("export.title");

    public IReadOnlyList<DatabaseOption> Databases { get; } =
        [.. workspace.Open.Databases.All.Select(database => new DatabaseOption(database.Id, database.Name, chosen.Contains(database.Id)))];

    private static string NameFor(IReadOnlyList<DatabaseOption> databases)
    {
        var name = databases is [var only] ? string.Join('_', only.Name.Split(Path.GetInvalidFileNameChars())) : "Hinkelstein";
        return $"{name}-{TimeProvider.System.GetUtcNow().ToLocalTime():yyyy-MM-dd}.hinkelstein";
    }

    [RelayCommand]
    private async Task ExportAsync()
    {
        IReadOnlyList<DatabaseOption> databases = [.. this.Databases.Where(option => option.IsChosen)];
        if (databases.Count == 0)
        {
            workspace.Activity.Warn(Texts.Get("export.nothing"));
            return;
        }

        var isSaved = false;
        var question = new Question { Title = this.Title, Message = string.Join('\n', databases.Select(option => option.Name)), Accept = Texts.Get("export.do") };
        await workspace.ConfirmAsync(question, async (confirmation, cancellation) =>
        {
            using var content = new MemoryStream();
            await Exporter.ExportAsync(workspace.Open, [.. databases.Select(option => option.Id)], content, confirmation, cancellation);
            isSaved = await workspace.Files.SaveAsync(
                this.Title,
                NameFor(databases),
                target => target.WriteAsync(content.ToArray(), cancellation).AsTask(),
                workspace.Settings.Current.TransferFolder);
        });
        if (isSaved && workspace.Navigator.Current == this)
        {
            workspace.Activity.Tell(Texts.Get("export.done"));
            workspace.Navigator.Back();
        }
    }
}
