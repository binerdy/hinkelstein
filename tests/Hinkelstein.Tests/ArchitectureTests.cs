using System.Text.RegularExpressions;

namespace Hinkelstein.Tests;

public sealed partial class ArchitectureTests
{
    private static readonly string Core = Path.Combine(FindRepository(), "src", "Hinkelstein.Core");

    [Fact]
    public void The_foundation_knows_nothing_about_the_features_above_it()
    {
        var violations = Directory.EnumerateFiles(Path.Combine(Core, "Foundation"), "*.cs", SearchOption.AllDirectories)
            .SelectMany(file => Usings().Matches(File.ReadAllText(file)).Select(match => (File: Path.GetFileName(file), Namespace: match.Groups[1].Value)))
            .Where(usage => !usage.Namespace.StartsWith("Foundation", StringComparison.Ordinal));

        Assert.Empty(violations);
    }

    [Fact]
    public void Namespaces_follow_folders()
    {
        var violations = Directory.EnumerateFiles(Core, "*.cs", SearchOption.AllDirectories)
            .Where(file => !File.ReadAllText(file).Contains($"namespace Hinkelstein.Core.{Path.GetRelativePath(Core, Path.GetDirectoryName(file)!).Replace(Path.DirectorySeparatorChar, '.')};", StringComparison.Ordinal));

        Assert.Empty(violations);
    }

    [GeneratedRegex(@"^using Hinkelstein\.Core\.([\w.]+);", RegexOptions.Multiline)]
    private static partial Regex Usings();

    private static string FindRepository()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(folder.FullName, "Hinkelstein.slnx")))
        {
            folder = folder.Parent!;
        }

        return folder.FullName;
    }
}
