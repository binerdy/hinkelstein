using Hinkelstein.App.Foundation;
using Hinkelstein.Core.Passwords;
using Hinkelstein.Core.Vaults;

namespace Hinkelstein.App.Databases;

public sealed class DatabaseCard
{
    public DatabaseCard(Database database, OpenVault vault)
    {
        this.Database = database;
        this.Entries = Texts.Format("overview.entries", database.Entries.Count);
        this.Linked = Join("noDevice", vault.Devices.Mine.Where(device => device.Databases?.Contains(database.Id) ?? true).Select(device => device.Name));
        this.Shared = database.IsMine
            ? Join("nobody", vault.Sharing.MembersOf(database.Id).Select(member => $"{database.NameOf(member.Person)} ({member.DeviceName})"))
            : Texts.Format("overview.sharedBy", database.NameOf(database.Owner));
        this.LastUsed = Texts.Ago(database.LastUsedAt);
        this.LastEdited = Texts.Ago(database.LastEditedAt);
    }

    public Database Database { get; }

    public string Name => this.Database.Name;

    public string Entries { get; }

    public string Linked { get; }

    public string Shared { get; }

    public string LastUsed { get; }

    public string LastEdited { get; }

    private static string Join(string emptyText, IEnumerable<string> names) => string.Join(", ", names) is { Length: > 0 } joined ? joined : Texts.Get(emptyText);
}
