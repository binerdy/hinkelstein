using Hinkelstein.App.Foundation;
using Hinkelstein.Core.Foundation.SecurityKeys;
using Hinkelstein.Core.Vaults;

namespace Hinkelstein.Tests.Support;

internal sealed class TestPlatform(string folder, FakeYubiKey yubiKey) : IPlatform, IUpdater
{
    public event EventHandler? Left;

    public bool IsAway { get; set; }

    public bool CanFill => true;

    public string TouchText => "busy.touch";

    public string DataFolder => folder;

    public string DeviceName => "Laptop";

    public IDeviceProtection Protection { get; } = new NoProtection();

    public bool HasShell => false;

    public string? CodeInSight { get; set; }

    public bool CanScanCodes => this.CodeInSight is not null;

    public IUpdater Updater => this;

    public bool CanUpdate => true;

    public ISecurityKey CreateSecurityKey(Dialogs dialogs) => yubiKey;

    public Task<string?> ScanCodeAsync(CancellationToken cancellation) => Task.FromResult(this.CodeInSight);

    public void ChooseForFilling()
    {
    }

    public bool CopySecret(string secret, TimeSpan lifetime) => false;

    public void BringToFront()
    {
    }

    public Task<string?> PrepareAsync(CancellationToken cancellation) => Task.FromResult<string?>(null);

    public void InstallAndRestart()
    {
    }

    public void LeaveApp() => this.Left?.Invoke(this, EventArgs.Empty);
}
