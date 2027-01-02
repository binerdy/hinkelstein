using Hinkelstein.App.Foundation;
using Hinkelstein.Core.Foundation.SecurityKeys;
using Hinkelstein.Core.Vaults;

namespace Hinkelstein.Tests.Support;

internal sealed class TestPlatform(string folder, FakeYubiKey yubiKey) : IPlatform, IUpdater
{
    public event EventHandler? Left;

    public bool IsAway { get; set; }

    public bool IsScreenLocked { get; set; }

    public bool NoticesScreenLock { get; init; } = true;

    public bool CanFill => true;

    public string TouchText => "busy.touch";

    public string DataFolder => folder;

    public string DeviceName => "Laptop";

    public IDeviceProtection Protection { get; } = new NoProtection();

    public bool HasShell { get; init; }

    public Action<string>? Copied { get; init; }

    public string? CodeInSight { get; set; }

    public bool CanScanCodes => this.CodeInSight is not null;

    public bool MayReachNetwork { get; set; } = true;

    public bool WillAllowNetwork { get; set; }

    public int NetworkQuestions { get; private set; }

    public IUpdater Updater => this;

    public bool CanUpdate => true;

    public string? NewVersion { get; set; }

    public int UpdateSearches { get; private set; }

    public bool IsUpdated { get; private set; }

    public ISecurityKey CreateSecurityKey(Dialogs dialogs) => yubiKey;

    public Task<string?> ScanCodeAsync(CancellationToken cancellation) => Task.FromResult(this.CodeInSight);

    public Task<bool> AskForNetworkAsync()
    {
        this.NetworkQuestions += this.MayReachNetwork ? 0 : 1;
        this.MayReachNetwork |= this.WillAllowNetwork;
        return Task.FromResult(this.MayReachNetwork);
    }

    public void ChooseForFilling()
    {
    }

    public bool CopySecret(string secret, TimeSpan lifetime)
    {
        this.Copied?.Invoke(secret);
        return this.Copied is not null;
    }

    public void BringToFront()
    {
    }

    public Task<string?> FindAsync(CancellationToken cancellation)
    {
        this.UpdateSearches++;
        return Task.FromResult(this.NewVersion);
    }

    public Task<string?> PrepareAsync(CancellationToken cancellation) => Task.FromResult(this.NewVersion);

    public void InstallAndRestart() => this.IsUpdated = true;

    public void LeaveApp() => this.Left?.Invoke(this, EventArgs.Empty);

    public void LockScreen()
    {
        this.IsScreenLocked = true;
        this.LeaveApp();
        this.IsScreenLocked = false;
    }
}
