using Hinkelstein.Core.Foundation.Programs;

namespace Hinkelstein.Core.Importing;

// The folder of pass and gopass: one encrypted file per entry, named by its path.
public static class PasswordStore
{
    private const string Extension = ".gpg";

    private static readonly EnumerationOptions Everything = new() { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint };

    public static string? FindUsual() => UsualFolders().FirstOrDefault(Directory.Exists);

    public static IReadOnlyList<ImportCandidate> Open(string folder, GnuPG gpg)
    {
        var files = Directory.EnumerateFiles(folder, "*", Everything)
            .Select(file => Path.GetRelativePath(folder, file))
            .Where(file => !IsHidden(file))
            .ToList();
        var entries = files.Where(file => file.EndsWith(Extension, StringComparison.OrdinalIgnoreCase)).Order(StringComparer.CurrentCultureIgnoreCase).ToList();
        if (entries.Count == 0)
        {
            throw new ImportException(files.Any(file => file.EndsWith(".age", StringComparison.OrdinalIgnoreCase)) ? ImportProblem.AgePasswordStore : ImportProblem.NoPasswordStore);
        }

        return [.. entries.Select(file => Describe(folder, file, gpg))];
    }

    private static ImportCandidate Describe(string folder, string file, GnuPG gpg)
    {
        var name = Path.GetFileNameWithoutExtension(file);
        var group = (Path.GetDirectoryName(file) ?? string.Empty).Replace(Path.DirectorySeparatorChar.ToString(), " / ", StringComparison.Ordinal);
        return new ImportCandidate(name, group, string.Empty, async cancellation =>
        {
            var content = await File.ReadAllBytesAsync(Path.Combine(folder, file), cancellation).ConfigureAwait(false);
            return await gpg.DecryptAsync(content, cancellation).ConfigureAwait(false) is { } decrypted ? PasswordStoreEntry.Read(name, group, decrypted) : null;
        });
    }

    // Git and the extensions of pass keep their own files in such folders.
    private static bool IsHidden(string file) => file.Split(Path.DirectorySeparatorChar).Any(part => part is ['.', ..]);

    private static IEnumerable<string> UsualFolders()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        yield return Environment.GetEnvironmentVariable("PASSWORD_STORE_DIR") ?? string.Empty;
        yield return Path.Combine(home, ".password-store");
        yield return Path.Combine(Environment.GetEnvironmentVariable("XDG_DATA_HOME") ?? Path.Combine(home, ".local", "share"), "gopass", "stores", "root");
        yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "gopass", "stores", "root");
    }
}
