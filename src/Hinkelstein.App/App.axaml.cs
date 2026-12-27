using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;
using Hinkelstein.App.Foundation;
using Hinkelstein.App.Frame;
using Hinkelstein.App.Requests;
using Hinkelstein.App.Settings;

namespace Hinkelstein.App;

public class App : Application
{
    // Set by the program of each platform before the app starts.
    public static Func<IPlatform>? CreatePlatform { get; set; }

    public Workspace? Workspace { get; private set; }

    public RequestDesk? Requests { get; private set; }

    private TopLevel? Top => this.ApplicationLifetime switch
    {
        IClassicDesktopStyleApplicationLifetime desktop => desktop.MainWindow,
        ISingleViewApplicationLifetime { MainView: { } view } => TopLevel.GetTopLevel(view),
        _ => null,
    };

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (CreatePlatform is not null)
        {
            this.Open(CreatePlatform());
        }

        base.OnFrameworkInitializationCompleted();
    }

    private static MainView CreateView(Workspace workspace) => new() { DataContext = new MainFrame(workspace) };

    private void Open(IPlatform platform)
    {
        var workspace = new Workspace(platform, new Files(() => this.Top?.StorageProvider), new SecretClipboard(() => this.Top?.Clipboard));
        this.Workspace = workspace;
        this.Requests = new RequestDesk(workspace);
        Texts.Use(workspace.Settings.Current.Language);
        this.UseTheme(workspace.Settings.Current.Theme);
        workspace.Start();

        switch (this.ApplicationLifetime)
        {
            case IClassicDesktopStyleApplicationLifetime desktop:
                desktop.MainWindow = new MainWindow { Content = CreateView(workspace) };
                break;
            case ISingleViewApplicationLifetime single:
                single.MainView = CreateView(workspace);
                break;
        }

        workspace.SettingsChanged += (_, _) => this.ApplySettings(workspace);
        if (platform.HasShell)
        {
            _ = this.Requests.ApplySettingsAsync();
        }
    }

    private void ApplySettings(Workspace workspace)
    {
        this.UseTheme(workspace.Settings.Current.Theme);
        if (workspace.Platform.HasShell)
        {
            _ = this.Requests!.ApplySettingsAsync();
        }

        var before = Texts.Culture;
        Texts.Use(workspace.Settings.Current.Language);
        if (!Equals(before, Texts.Culture))
        {
            this.ShowInNewLanguage(workspace);
        }
    }

    private void ShowInNewLanguage(Workspace workspace)
    {
        workspace.Navigator.Start(new SettingsPage(workspace));
        if (this.Top is Window window)
        {
            window.Content = CreateView(workspace);
        }
        else if (this.ApplicationLifetime is ISingleViewApplicationLifetime single)
        {
            single.MainView = CreateView(workspace);
        }
    }

    private void UseTheme(AppTheme theme) => this.RequestedThemeVariant = theme switch
    {
        AppTheme.Light => ThemeVariant.Light,
        AppTheme.Dark => ThemeVariant.Dark,
        _ => ThemeVariant.Default,
    };
}
