namespace Hinkelstein.Cli.Running;

// Windows looks into the current folder first, where a downloaded project could hide a program of the same name.
internal static class ProgramFinder
{
    private static readonly string[] WindowsPrograms = [".com", ".exe", ".bat", ".cmd"];

    public static string Find(string program) => Find(program, Environment.GetEnvironmentVariable("PATH") ?? string.Empty);

    internal static string Find(string program, string searchPath)
    {
        if (program.AsSpan().ContainsAny('/', '\\'))
        {
            return Path.GetFullPath(program);
        }

        return searchPath.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Select(folder => folder.Trim('"'))
            .Where(Path.IsPathFullyQualified)
            .SelectMany(folder => NamesOf(program).Select(name => Path.Combine(folder, name)))
            .FirstOrDefault(File.Exists) ?? throw new UsageException($"'{program}' was not found. For a program in this folder write ./{program}.");
    }

    private static IEnumerable<string> NamesOf(string program) =>
        OperatingSystem.IsWindows() && !Path.HasExtension(program)
            ? WindowsPrograms.Select(extension => program + extension)
            : [program];
}
