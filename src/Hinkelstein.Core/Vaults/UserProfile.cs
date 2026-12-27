using Hinkelstein.Core.Foundation.Cryptography;

namespace Hinkelstein.Core.Vaults;

public sealed class UserProfile
{
    private readonly VaultSession session;

    internal UserProfile(VaultSession session) => this.session = session;

    public string UserName => this.session.Keyring.UserName;

    // Derived from the person's key, so nobody can claim someone else's.
    public string ShortId => Fingerprint.Shorten(this.session.Person.Id);

    public string DisplayName => this.UserName.Length > 0 ? this.UserName : this.ShortId;

    public string DeviceName => this.session.Device.Name;

    public void Rename(string userName)
    {
        this.session.Keyring.UserName = userName;
        foreach (var database in this.session.Databases)
        {
            database.IntroduceMe(this.UserName);
        }
    }
}
