namespace Hinkelstein.Core.Vaults;

public sealed record VaultPlace(string Folder, IDeviceProtection Protection, TimeProvider Time)
{
    internal string LockPath => Path.Combine(this.Folder, "vault.lock");

    internal string PendingLockPath => Path.Combine(this.Folder, "vault.pending");

    internal string DevicePath => Path.Combine(this.Folder, "device.bin");

    internal string DatabasesFolder => Path.Combine(this.Folder, "databases");

    internal string InvitationsFolder => Path.Combine(this.Folder, "invitations");
}
