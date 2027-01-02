using Hinkelstein.App.Foundation;
using Hinkelstein.Core.Foundation.SecurityKeys;
using Hinkelstein.Core.Foundation.SecurityKeys.Ctap;
using Hinkelstein.Core.Vaults;
using Hinkelstein.IPhone.SecurityKeys;

namespace Hinkelstein.IPhone;

internal sealed class PhonePlatform : IPlatform
{
    public PhonePlatform()
    {
        var notices = NSNotificationCenter.DefaultCenter;
        notices.AddObserver(UIApplication.DidEnterBackgroundNotification, _ => this.Leave());
        notices.AddObserver(UIApplication.WillEnterForegroundNotification, _ => this.Enter());
        notices.AddObserver(UIApplication.WillResignActiveNotification, _ => PrivacyCover.Show());
        notices.AddObserver(UIApplication.DidBecomeActiveNotification, _ => PrivacyCover.Hide());
    }

    public event EventHandler? Left;

    public event EventHandler? Entered;

    public bool IsAway { get; private set; }

    public bool IsScreenLocked => false;

    // iOS tells it only when there is a passcode, and never to a sleeping app.
    public bool NoticesScreenLock => false;

    public string DataFolder { get; } = CreateDataFolder();

    public string DeviceName => UIDevice.CurrentDevice.Name;

    public IDeviceProtection Protection { get; } = new KeychainProtection();

    public bool HasShell => false;

    public bool CanFill => false;

    public string TouchText => "busy.hold.iphone";

    public bool CanScanCodes => true;

    public IUpdater Updater { get; } = new StoreUpdater();

    public ISecurityKey CreateSecurityKey(Dialogs dialogs) => new CtapSecurityKey(new NfcConnector(), new PinDialog(dialogs));

    public Task<string?> ScanCodeAsync(CancellationToken cancellation) => CodeScanner.ScanAsync(cancellation);

    public bool CopySecret(string secret, TimeSpan lifetime)
    {
        SecretPasteboard.Copy(secret, lifetime);
        return true;
    }

    public void BringToFront()
    {
    }

    public void ChooseForFilling()
    {
    }

    // The iCloud backup of the phone must not contain the vault; Hinkelstein makes its own backups.
    private static string CreateDataFolder()
    {
        var support = NSFileManager.DefaultManager.GetUrls(NSSearchPathDirectory.ApplicationSupportDirectory, NSSearchPathDomain.User)[0].Path!;
        var folder = Directory.CreateDirectory(Path.Combine(support, "Hinkelstein")).FullName;
        using var address = NSUrl.FromFilename(folder);
        address.SetResource(NSUrl.IsExcludedFromBackupKey, NSNumber.FromBoolean(true));
        return folder;
    }

    private void Leave()
    {
        this.IsAway = true;
        this.Left?.Invoke(this, EventArgs.Empty);
    }

    private void Enter()
    {
        this.IsAway = false;
        this.Entered?.Invoke(this, EventArgs.Empty);
    }
}
