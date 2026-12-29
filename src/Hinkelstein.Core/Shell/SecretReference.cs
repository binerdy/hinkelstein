using Hinkelstein.Core.Passwords;
using Hinkelstein.Core.Vaults;

namespace Hinkelstein.Core.Shell;

// Written as database/title or database/title/field, for example dev/api/username.
internal static class SecretReference
{
    private static readonly Dictionary<string, Func<Entry, string>> Fields = new(StringComparer.OrdinalIgnoreCase)
    {
        ["username"] = entry => entry.UserName,
        ["password"] = entry => entry.Password,
        ["website"] = entry => entry.Website,
        ["notes"] = entry => entry.Notes,
        ["certificate"] = entry => entry.Certificate,
        ["public-key"] = entry => entry.PublicKey,
        ["private-key"] = entry => entry.PrivateKey,
    };

    public static (Database Database, Entry Entry, string Value) Read(string reference, OpenVault vault)
    {
        var (path, field) = SplitField(reference);
        var (database, entry) = Find(path, reference, vault);
        field ??= MainFieldOf(entry.Kind);
        if (entry.UseOnly && IsSecret(field))
        {
            throw new ShellException(ShellProblem.UseOnly, reference);
        }

        var value = Fields[field](entry);
        return value.Length > 0 ? (database, entry, value) : throw new ShellException(ShellProblem.NotFound, reference);
    }

    public static (Database Database, Entry Entry) Find(string reference, OpenVault vault) => Find(reference, reference, vault);

    private static (Database Database, Entry Entry) Find(string path, string reference, OpenVault vault)
    {
        var matches = vault.Databases.All
            .Where(database => path.StartsWith($"{database.Name}/", StringComparison.OrdinalIgnoreCase))
            .SelectMany(database => database.Entries
                .Where(entry => entry.Title.Equals(path[(database.Name.Length + 1)..], StringComparison.OrdinalIgnoreCase))
                .Select(entry => (database, entry)))
            .ToList();
        return matches.Count switch
        {
            0 => throw new ShellException(ShellProblem.NotFound, reference),
            1 => matches[0],
            _ => throw new ShellException(ShellProblem.Ambiguous, reference),
        };
    }

    private static (string Path, string? Field) SplitField(string reference)
    {
        var slash = reference.LastIndexOf('/', StringComparison.Ordinal);
        var isField = slash > 0 && reference.IndexOf('/', StringComparison.Ordinal) != slash && Fields.ContainsKey(reference[(slash + 1)..]);
        return isField ? (reference[..slash], reference[(slash + 1)..]) : (reference, null);
    }

    private static bool IsSecret(string field) =>
        field.Equals("private-key", StringComparison.OrdinalIgnoreCase) || field.Equals("password", StringComparison.OrdinalIgnoreCase);

    private static string MainFieldOf(EntryKind kind) => kind switch
    {
        EntryKind.KeyPair => "private-key",
        EntryKind.Certificate => "certificate",
        EntryKind.Note => "notes",
        _ => "password",
    };
}
