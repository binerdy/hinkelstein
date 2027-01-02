using System.Runtime.Versioning;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using Hinkelstein.App.Foundation;
using Hinkelstein.Core.Foundation.SecurityKeys;
using Hinkelstein.Core.Foundation.SecurityKeys.Ctap;
using Hinkelstein.Core.Vaults;
using Hinkelstein.Desktop.Linux;
using Hinkelstein.Desktop.Updating;
using Hinkelstein.Desktop.Windows;
using Microsoft.Win32;

namespace Hinkelstein.Desktop;

internal sealed class DesktopPlatform : IPlatform
{
    public DesktopPlatform(SingleInstance instance)
    {
        instance.Knocked += (_, _) => Dispatcher.UIThread.Post(this.BringToFront);
        if (OperatingSystem.IsWindows())
        {
            this.WatchScreenLock();
        }
    }

    public event EventHandler? Left;

    public bool IsAway => false;

    public bool IsScreenLocked { get; private set; }

    public bool NoticesScreenLock => OperatingSystem.IsWindows();

    public string DataFolder => DesktopFolders.Data;

    public string DeviceName => Environment.MachineName;

    public IDeviceProtection Protection { get; } = OperatingSystem.IsWindows() ? new WindowsProtection() : new OwnerOnlyProtection(DesktopFolders.Data);

    public bool HasShell => true;

    public bool CanFill => false;

    public string TouchText => "busy.touch";

    public bool CanScanCodes => false;

    public IUpdater Updater { get; } = new DesktopUpdater();

    private static Window? Window => (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow;

    public bool IsFrom(string publisher, string program) => !OperatingSystem.IsWindows() || ProgramSignature.IsFrom(publisher, program);

    public ISecurityKey CreateSecurityKey(Dialogs dialogs) =>
        WindowsSecurityKey.IsSupported
            ? new WindowsSecurityKey(() => Window?.TryGetPlatformHandle()?.Handle ?? 0)
            : new CtapSecurityKey(new HidrawConnector(), new PinDialog(dialogs));

    public Task<string?> ScanCodeAsync(CancellationToken cancellation) => Task.FromResult<string?>(null);

    public bool CopySecret(string secret, TimeSpan lifetime) => false;

    public void BringToFront()
    {
        if (Window is { } window)
        {
            window.Show();
            window.WindowState = window.WindowState == WindowState.Minimized ? WindowState.Normal : window.WindowState;
            window.Topmost = true;
            window.Activate();
            window.Topmost = false;
        }
    }

    public void ChooseForFilling()
    {
    }

    [SupportedOSPlatform("windows")]
    private void WatchScreenLock() => SystemEvents.SessionSwitch += (_, change) =>
    {
        if (change.Reason is SessionSwitchReason.SessionLock or SessionSwitchReason.ConsoleDisconnect or SessionSwitchReason.RemoteDisconnect)
        {
            this.IsScreenLocked = true;
            Dispatcher.UIThread.Post(() => this.Left?.Invoke(this, EventArgs.Empty));
        }
        else if (change.Reason is SessionSwitchReason.SessionUnlock or SessionSwitchReason.ConsoleConnect or SessionSwitchReason.RemoteConnect)
        {
            this.IsScreenLocked = false;
        }
    };
}
