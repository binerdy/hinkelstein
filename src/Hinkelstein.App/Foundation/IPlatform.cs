using Hinkelstein.Core.Foundation.SecurityKeys;
using Hinkelstein.Core.Vaults;

namespace Hinkelstein.App.Foundation;

// Everything that differs between phone and computer.
public interface IPlatform
{
    // The user left the app or locked the screen.
    event EventHandler? Left;

    // The user has left and not come back yet.
    bool IsAway { get; }

    bool IsScreenLocked { get; }

    // Without this, the list of names cannot stay open, because nobody would close it behind the user.
    bool NoticesScreenLock { get; }

    string DataFolder { get; }

    string DeviceName { get; }

    IDeviceProtection Protection { get; }

    // Only computers run programs that ask for passwords.
    bool HasShell { get; }

    // Only phones offer to fill logins into other apps.
    bool CanFill { get; }

    // Key of the text that says how to confirm with the YubiKey here.
    string TouchText { get; }

    bool CanScanCodes { get; }

    // Since Android 17, other devices in the same network stay hidden until the user agrees.
    bool MayReachNetwork => true;

    IUpdater Updater { get; }

    // Only Windows programs say who made them, so elsewhere there is nothing to check.
    bool IsFrom(string publisher, string program) => true;

    ISecurityKey CreateSecurityKey(Dialogs dialogs);

    Task<string?> ScanCodeAsync(CancellationToken cancellation);

    Task<bool> AskForNetworkAsync() => Task.FromResult(true);

    // False if the clipboard needs no special treatment here.
    bool CopySecret(string secret, TimeSpan lifetime);

    void BringToFront();

    // Opens the settings of the phone where Hinkelstein is chosen for filling.
    void ChooseForFilling();
}
