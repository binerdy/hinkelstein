using CommunityToolkit.Mvvm.ComponentModel;

namespace Hinkelstein.App.Devices;

public sealed partial class DatabaseOption(string id, string name, bool isChosen) : ObservableObject
{
    public string Id => id;

    public string Name => name;

    [ObservableProperty]
    public partial bool IsChosen { get; set; } = isChosen;
}
