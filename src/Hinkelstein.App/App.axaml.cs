using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;
using Hinkelstein.App.Foundation;
using Hinkelstein.App.Frame;
using Hinkelstein.App.Requests;
using Hinkelstein.App.Settings;

namespace Hinkelstein.App;

public class App : Application
{
    // Phones may throw a view away and ask for a new one, so the app keeps track of the latest.
    private ContentControl? view;
    private MainFrame? frame;

    // Set by the program of each platform before the app starts.
    public static Func<IPlatform>? CreatePlatform { get; set; }

    public Workspace? Workspace { get; private set; }

    public RequestDesk? Requests { get; private set; }

    private TopLevel? Top => this.ApplicationLifetime switch
    {
        IClassicDesktopStyleApplicationLifetime desktop => desktop.MainWindow,
        _ => TopLevel.GetTopLevel(this.view),
    };

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    // A phone draws nothing while the app is hidden, so whatever changed in that time stays half empty.
    public void ShowAgain()
    {
        this.Workspace?.NoteReturn();
        if (this.Workspace is { Files.IsPicking: false })
        {
            this.view?.Content = new MainView { DataContext = this.frame };
        }
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (CreatePlatform is not null)
        {
            this.Open(CreatePlatform());
        }

        base.OnFrameworkInitializationCompleted();
    }

    private ContentControl ShowIn(Workspace workspace)
    {
        this.view = new ContentControl
        {
            Content = this.CreateView(workspace),
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Stretch,
        };
        TopLevel.SetAutoSafeAreaPadding(this.view, false);
        return this.view;
    }

    private void Open(IPlatform platform)
    {
        var workspace = new Workspace(platform, new Files(() => this.Top?.StorageProvider), new SecretClipboard(() => this.Top?.Clipboard, platform.CopySecret));
        this.Workspace = workspace;
        this.Requests = new RequestDesk(workspace);
        Texts.Use(workspace.Settings.Current.Language);
        this.UseTheme(workspace.Settings.Current.Theme);
        workspace.Start();

        switch (this.ApplicationLifetime)
        {
            case IClassicDesktopStyleApplicationLifetime desktop:
                desktop.MainWindow = new MainWindow { Content = this.ShowIn(workspace) };
                break;
            case IActivityApplicationLifetime activity:
                activity.MainViewFactory = () => this.ShowIn(workspace);
                break;
            case ISingleViewApplicationLifetime single:
                single.MainView = this.ShowIn(workspace);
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
        this.view?.Content = this.CreateView(workspace);
    }

    private MainView CreateView(Workspace workspace)
    {
        this.frame = new MainFrame(workspace);
        return new MainView { DataContext = this.frame };
    }

    private void UseTheme(AppTheme theme) => this.RequestedThemeVariant = theme switch
    {
        AppTheme.Light => ThemeVariant.Light,
        AppTheme.Dark => ThemeVariant.Dark,
        _ => ThemeVariant.Default,
    };
}
