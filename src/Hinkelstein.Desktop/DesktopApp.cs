using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform;
using Hinkelstein.App.Foundation;
using Hinkelstein.App.Frame;
using Hinkelstein.Desktop.Linux.Typing;
using Hinkelstein.Desktop.Typing;
using Hinkelstein.Desktop.Windows;

namespace Hinkelstein.Desktop;

// Keeps running next to the clock, because linked devices, shells and browsers rely on it.
internal sealed class DesktopApp : App.App
{
    private static readonly Uri IconAddress = new UriBuilder("avares", "Hinkelstein") { Path = "Assets/Hinkelstein.ico" }.Uri;

    public override void OnFrameworkInitializationCompleted()
    {
        base.OnFrameworkInitializationCompleted();
        if (this.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime { MainWindow: { } window } desktop || this.Workspace is not { } workspace)
        {
            return;
        }

        desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        using var icon = AssetLoader.Open(IconAddress);
        window.Icon = new WindowIcon(icon);
        this.AddTrayIcon(desktop, window, workspace);
        window.Closing += (_, closing) =>
        {
            if (closing.CloseReason == WindowCloseReason.WindowClosing)
            {
                closing.Cancel = true;
                workspace.PutAway();
                window.Hide();
            }
        };
        var typing = TypingSystem() is { } system ? new TypingDesk(workspace, system) : null;

        desktop.Exit += (_, _) =>
        {
            typing?.Dispose();
            workspace.Lock();
        };
    }

    private static ITypingSystem? TypingSystem() =>
        OperatingSystem.IsWindows() ? new WindowsTyping() : X11Typing.TryOpen();

    private void AddTrayIcon(IClassicDesktopStyleApplicationLifetime desktop, Window window, Workspace workspace)
    {
        var open = new NativeMenuItem(Texts.Get("tray.open"));
        open.Click += (_, _) => workspace.Platform.BringToFront();
        var quit = new NativeMenuItem(Texts.Get("tray.quit"));
        quit.Click += (_, _) => desktop.Shutdown();
        var tray = new TrayIcon { Icon = window.Icon, ToolTipText = "Hinkelstein", Menu = [open, quit] };
        tray.Clicked += (_, _) => workspace.Platform.BringToFront();
        TrayIcon.SetIcons(this, [tray]);
    }
}
