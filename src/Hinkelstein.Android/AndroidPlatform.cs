using Android.Content;
using Android.Net.Wifi;
using Android.OS;
using Android.Provider;
using Hinkelstein.Android.SecurityKeys;
using Hinkelstein.App.Foundation;
using Hinkelstein.Core.Foundation.SecurityKeys;
using Hinkelstein.Core.Foundation.SecurityKeys.Ctap;
using Hinkelstein.Core.Vaults;

namespace Hinkelstein.Android;

internal sealed class AndroidPlatform : IPlatform
{
    private readonly Application application;
    private readonly Foreground foreground;
    private readonly NfcReader nfc;
    private readonly ScreenLock screenLock;

    public AndroidPlatform(Application application, Foreground foreground)
    {
        this.application = application;
        this.foreground = foreground;
        this.nfc = new NfcReader(this.foreground);
        this.Updater = new AndroidUpdater(application);
        application.RegisterActivityLifecycleCallbacks(this.foreground);
        this.foreground.Left += (_, _) => this.Left?.Invoke(this, EventArgs.Empty);
        this.screenLock = new ScreenLock(application);
        this.screenLock.Locked += (_, _) => this.Left?.Invoke(this, EventArgs.Empty);
        this.HearOtherDevices();
    }

    public event EventHandler? Left;

    public bool IsAway => this.foreground.IsAway;

    public bool IsScreenLocked => this.screenLock.IsLocked;

    public bool NoticesScreenLock => true;

    public string DataFolder => this.application.NoBackupFilesDir!.AbsolutePath;

    public string DeviceName => Settings.Global.GetString(this.application.ContentResolver, "device_name") ?? Build.Model ?? "Android";

    public IDeviceProtection Protection { get; } = new KeystoreProtection();

    public bool HasShell => false;

    public bool CanFill => true;

    public string TouchText => "busy.hold";

    public bool CanScanCodes => true;

    public bool MayReachNetwork => MainActivity.MayReachNetwork(this.application);

    public IUpdater Updater { get; }

    public ISecurityKey CreateSecurityKey(Dialogs dialogs) => new CtapSecurityKey(new PhoneConnector(this.foreground, this.nfc), new PinDialog(dialogs));

    public Task<string?> ScanCodeAsync(CancellationToken cancellation) =>
        this.foreground.Activity is { } activity ? CodeScanner.ScanAsync(activity, cancellation) : Task.FromResult<string?>(null);

    public Task<bool> AskForNetworkAsync() =>
        this.foreground.Activity is MainActivity screen ? screen.AskForNetworkAsync() : Task.FromResult(this.MayReachNetwork);

    public bool CopySecret(string secret, TimeSpan lifetime)
    {
        SecretClip.Copy(this.application, secret, lifetime);
        return true;
    }

    public void BringToFront()
    {
    }

    public void ChooseForFilling()
    {
        // Since Android 15, one page of the settings decides about logins and passkeys.
        var page = OperatingSystem.IsAndroidVersionAtLeast(35) ? Settings.ActionCredentialProvider : Settings.ActionRequestSetAutofillService;
        using var intent = new Intent(page, global::Android.Net.Uri.Parse($"package:{this.application.PackageName}"));
        this.foreground.Activity?.StartActivity(intent);
    }

    // Phones drop network broadcasts to save power unless an app asks for them.
    private void HearOtherDevices()
    {
        var wifi = (WifiManager)this.application.GetSystemService(Context.WifiService)!;
        var hearing = wifi.CreateMulticastLock("hinkelstein")!;
        hearing.SetReferenceCounted(false);
        this.foreground.Entered += (_, _) => hearing.Acquire();
        this.foreground.Left += (_, _) => hearing.Release();
    }
}
