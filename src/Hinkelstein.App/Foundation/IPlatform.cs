using Hinkelstein.Core.Foundation.SecurityKeys;
using Hinkelstein.Core.Vaults;

namespace Hinkelstein.App.Foundation;

// Everything that differs between phone and computer.
public interface IPlatform
{
    // The user left the app or locked the screen.
    event EventHandler? Left;

    string DataFolder { get; }

    string DeviceName { get; }

    IDeviceProtection Protection { get; }

    // Only computers run programs that ask for passwords.
    bool HasShell { get; }

    bool CanScanCodes { get; }

    IUpdater Updater { get; }

    ISecurityKey CreateSecurityKey(Dialogs dialogs);

    Task<string?> ScanCodeAsync(CancellationToken cancellation);

    void BringToFront();
}
