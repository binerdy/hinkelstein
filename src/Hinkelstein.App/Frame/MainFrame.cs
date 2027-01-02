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
    private bool isFollowing;

    public MainFrame(Workspace workspace)
    {
        this.Workspace = workspace;
        this.Sections =
        [
            new Section(Texts.Get("overview.title"), "IconVault", typeof(OverviewPage), () => new OverviewPage(workspace)),
            new Section(Texts.Get("devices.title"), "IconDevices", typeof(DevicesPage), () => new DevicesPage(workspace)),
            new Section(Texts.Get("keys.title"), "IconKey", typeof(SecurityKeysPage), () => new SecurityKeysPage(workspace)),
            new Section(Texts.Get("settings.title"), "IconSettings", typeof(SettingsPage), () => new SettingsPage(workspace)),
        ];
        this.Navigator.PropertyChanged += (_, _) => this.Follow();
        this.Workspace.PropertyChanged += (_, _) => this.OnPropertyChanged(nameof(this.ShowsNews));
        this.Follow();
    }

    public Workspace Workspace { get; }

    public Navigator Navigator => this.Workspace.Navigator;

    public Dialogs Dialogs => this.Workspace.Dialogs;

    public Activity Activity => this.Workspace.Activity;

    public UpdateDesk Updates => this.Workspace.Updates;

    public TunnelDesk Tunnels => this.Workspace.Tunnels;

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

    public bool ShowsNews => this.Workspace.HasNews && this.Navigator.Current is not SyncPage;

    public string Version => AppVersion.Installed;

    public void NoteActivity() => this.Workspace.NoteActivity();

    [RelayCommand]
    private Task ShowNewsAsync() => this.Workspace.WakeAsync(_ => Task.CompletedTask);

    [RelayCommand]
    private void Lock() => this.Workspace.Lock();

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
        this.ShowsSections = this.Workspace.IsOpen && this.Navigator.Current is not Welcome.RecoveryCodePage;
        this.Section = this.Sections.FirstOrDefault(section => section.RootPage == this.Navigator.Root?.GetType());
        this.isFollowing = false;
        this.OnPropertyChanged(nameof(this.ShowsNews));
    }
}
