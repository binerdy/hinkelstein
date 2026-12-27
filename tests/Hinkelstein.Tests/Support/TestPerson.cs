using Hinkelstein.Core.Vaults;

namespace Hinkelstein.Tests.Support;

internal sealed class TestPerson : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "hinkelstein-tests", Guid.NewGuid().ToString("N"));

    private TestPerson() => this.Place = new VaultPlace(this.folder, new NoProtection(), TimeProvider.System);

    public FakeYubiKey YubiKey { get; init; } = new();

    public VaultPlace Place { get; }

    public Vault Vault { get => field ?? throw new InvalidOperationException("No vault yet."); set; }

    public OpenVault Open
    {
        get => this.OpenIfUnlocked ?? throw new InvalidOperationException("Not open yet.");
        set => this.OpenIfUnlocked = value;
    }

    public OpenVault? OpenIfUnlocked { get; private set; }

    public string RecoveryCode { get; private set; } = string.Empty;

    public static async Task<TestPerson> WithNewVault(string name, FakeYubiKey? yubiKey = null)
    {
        var person = new TestPerson { YubiKey = yubiKey ?? new FakeYubiKey() };
        var created = await Vault.CreateAsync(person.Place, name + "'s phone", "Blue key", person.YubiKey, default);
        (person.Vault, person.Open, person.RecoveryCode) = (created.Vault, created.Open, created.RecoveryCode);
        person.Open.Profile.Rename(name);
        return person;
    }

    public static TestPerson WithoutVault(FakeYubiKey yubiKey) => new() { YubiKey = yubiKey };

    public Task<Confirmation> Confirm() => this.Open.ConfirmAsync(this.YubiKey, default);

    public async Task Reopen()
    {
        this.Lock();
        this.Vault = Vault.Load(this.Place);
        this.Open = await this.UnlockWith(this.YubiKey);
    }

    public Task<OpenVault> UnlockWith(FakeYubiKey yubiKey) => this.Vault.UnlockAsync(new YubiKeyOpener(yubiKey), default);

    public Task<OpenVault> UnlockWith(string recoveryCode) => this.Vault.UnlockAsync(new RecoveryCodeOpener(recoveryCode), default);

    public void Lock()
    {
        this.OpenIfUnlocked?.Dispose();
        this.Vault.Dispose();
    }

    public string AllFilesAsText() =>
        string.Concat(Directory.EnumerateFiles(this.folder, "*", SearchOption.AllDirectories)
            .Where(path => !path.EndsWith("device.bin", StringComparison.Ordinal))
            .Select(File.ReadAllText));

    public void Dispose()
    {
        if (Directory.Exists(this.folder))
        {
            Directory.Delete(this.folder, recursive: true);
        }
    }

    private sealed class NoProtection : IDeviceProtection
    {
        public ReadOnlyMemory<byte> Protect(ReadOnlySpan<byte> plaintext) => plaintext.ToArray();

        public ReadOnlyMemory<byte> Unprotect(ReadOnlySpan<byte> ciphertext) => ciphertext.ToArray();
    }
}
