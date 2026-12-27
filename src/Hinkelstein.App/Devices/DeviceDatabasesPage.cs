using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hinkelstein.App.Foundation;
using Hinkelstein.App.Frame;
using Hinkelstein.Core.Devices;

namespace Hinkelstein.App.Devices;

public sealed partial class DeviceDatabasesPage(Workspace workspace, LinkedDevice device) : Page
{
    public override string Title => device.Name;

    [ObservableProperty]
    public partial bool GetsEverything { get; set; } = device.Databases is null;

    public IReadOnlyList<DatabaseOption> Databases { get; } =
        [.. workspace.Open.Databases.All.Select(database => new DatabaseOption(database.Id, database.Name, device.Databases?.Contains(database.Id) ?? true))];

    [RelayCommand]
    private async Task SaveAsync()
    {
        IReadOnlyList<string>? chosen = this.GetsEverything ? null : [.. this.Databases.Where(option => option.IsChosen).Select(option => option.Id)];
        var question = new Question { Title = Texts.Format("device.databases", device.Name), Message = Texts.Get("device.databasesHelp"), Accept = Texts.Get("save") };
        if (await workspace.ConfirmAsync(question, confirmation => workspace.Open.Devices.ChooseDatabases(device.Id, chosen, confirmation)))
        {
            workspace.Navigator.Back();
        }
    }
}
