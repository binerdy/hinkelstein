using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hinkelstein.App.Databases;
using Hinkelstein.App.Devices;
using Hinkelstein.App.Foundation;
using Hinkelstein.App.SecurityKeys;
using Hinkelstein.App.Settings;
using Hinkelstein.App.Updating;

namespace Hinkelstein.App.Frame;

public sealed partial class MainFrame : ObservableObject
{
    private readonly Workspace workspace;
    private bool isFollowing;

    public MainFrame(Workspace workspace)
    {
        this.workspace = workspace;
        this.Sections =
        [
            new Section(Texts.Get("overview.title"), "IconVault", typeof(OverviewPage), () => new OverviewPage(workspace)),
            new Section(Texts.Get("devices.title"), "IconDevices", typeof(DevicesPage), () => new DevicesPage(workspace)),
            new Section(Texts.Get("keys.title"), "IconKey", typeof(SecurityKeysPage), () => new SecurityKeysPage(workspace)),
            new Section(Texts.Get("settings.title"), "IconSettings", typeof(SettingsPage), () => new SettingsPage(workspace)),
        ];
        this.Navigator.PropertyChanged += (_, _) => this.Follow();
        this.Follow();
    }

    public Navigator Navigator => this.workspace.Navigator;

    public Dialogs Dialogs => this.workspace.Dialogs;

    public Activity Activity => this.workspace.Activity;

    public UpdateDesk Updates => this.workspace.Updates;

    public TunnelDesk Tunnels => this.workspace.Tunnels;

    public IReadOnlyList<Section> Sections { get; }

    [ObservableProperty]
    public partial Section? Section { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsSideBar), nameof(ShowsBottomBar))]
    public partial bool ShowsSections { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsSideBar), nameof(ShowsBottomBar))]
    public partial bool IsWide { get; set; }

    public bool ShowsSideBar => this.ShowsSections && this.IsWide;

    public bool ShowsBottomBar => this.ShowsSections && !this.IsWide;

    public string Version => AppVersion.Installed;

    public void NoteActivity() => this.workspace.NoteActivity();

    [RelayCommand]
    private void Lock() => this.workspace.Lock();

    partial void OnSectionChanged(Section? value)
    {
        if (!this.isFollowing && value is not null)
        {
            this.Navigator.Start(value.Create());
        }
    }

    private void Follow()
    {
        this.isFollowing = true;
        this.ShowsSections = this.workspace.IsOpen && this.Navigator.Current is not Welcome.RecoveryCodePage;
        this.Section = this.Sections.FirstOrDefault(section => section.RootPage == this.Navigator.Root?.GetType());
        this.isFollowing = false;
    }
}
