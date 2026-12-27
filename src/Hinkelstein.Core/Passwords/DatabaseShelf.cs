using Hinkelstein.Core.Foundation.Records;
using Hinkelstein.Core.Vaults;

namespace Hinkelstein.Core.Passwords;

public sealed class DatabaseShelf
{
    private readonly VaultSession session;

    internal DatabaseShelf(VaultSession session) => this.session = session;

    public IReadOnlyList<Database> All => [.. this.session.Databases.OrderBy(database => database.Name, StringComparer.CurrentCultureIgnoreCase)];

    // Broken on the disk of this device; a backup or another device brings them back.
    public int DamagedCount => this.session.DamagedDatabases.Count;

    public Database? Find(string id) => this.session.FindDatabase(id);

    public Database Create(string name)
    {
        var id = Database.NewId();
        using (var keys = KeyChain.Create(this.session.Place.Time))
        {
            this.session.Keyring.StoreDatabase(id, this.session.Person.Id, keys);
        }

        var database = this.session.Open(id, this.session.Person.Id);
        database.Rename(name);
        database.IntroduceMe(this.session.Keyring.UserName);
        return database;
    }

    public void DeleteEverywhere(string id, Confirmation confirmation)
    {
        confirmation.Use();
        this.session.Keyring.RemoveDatabase(id);
        this.DeleteFiles(id);
    }

    public void DeleteFromThisDevice(string id, Confirmation confirmation)
    {
        confirmation.Use();
        this.session.Device.Decline(id);
        this.DeleteFiles(id);
    }

    private void DeleteFiles(string id)
    {
        this.session.Close(id);
        this.session.Vault.DeleteFiles(id);
    }
}
