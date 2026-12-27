using Hinkelstein.Core.Passwords;
using Hinkelstein.Core.Vaults;

namespace Hinkelstein.Core.Filling;

public static class LoginFinder
{
    public static IReadOnlyList<FoundLogin> For(string page, OpenVault vault) =>
        [.. All(vault).Where(login => WebAddress.Matches(login.Entry.Website, page))];

    public static IReadOnlyList<FoundLogin> All(OpenVault vault) =>
        [.. vault.Databases.All
            .SelectMany(database => database.Entries.Select(entry => new FoundLogin(database, entry)))
            .Where(login => login.Entry.Kind == EntryKind.Login)
            .OrderByDescending(login => login.Entry.LastUsedAt)];
}
