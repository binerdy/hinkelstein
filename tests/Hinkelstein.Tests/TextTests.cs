using System.Text.RegularExpressions;
using Hinkelstein.App.Foundation;
using Hinkelstein.Tests.Support;

namespace Hinkelstein.Tests;

public sealed partial class TextTests
{
    private static readonly string[] SourceFolders = ["Hinkelstein.App", "Hinkelstein.Desktop", "Hinkelstein.Android"];

    [Fact]
    public void All_languages_say_the_same_things_with_the_same_gaps()
    {
        var english = Texts.Load("en");
        foreach (var language in Texts.Languages.Keys)
        {
            var translated = Texts.Load(language);
            Assert.Equal(english.Keys.Order(), translated.Keys.Order());
            Assert.All(english, text => Assert.Equal(GapsOf(text.Value), GapsOf(translated[text.Key])));
        }
    }

    [Fact]
    public void Every_text_that_is_used_exists()
    {
        var known = Texts.Load("en");
        var used = SourceFolders
            .Select(folder => Path.Combine(Repository.Folder, "src", folder))
            .Where(Directory.Exists)
            .SelectMany(folder => Directory.EnumerateFiles(folder, "*.*", SearchOption.AllDirectories))
            .Where(file => file.EndsWith(".cs", StringComparison.Ordinal) || file.EndsWith(".axaml", StringComparison.Ordinal))
            .SelectMany(file => UsedTexts().Matches(File.ReadAllText(file)))
            .Select(match => match.Groups.Values.Skip(1).First(group => group.Success).Value)
            .Distinct();

        Assert.DoesNotContain(used, key => !known.ContainsKey(key));
    }

    private static IEnumerable<string> GapsOf(string text) => Gaps().Matches(text).Select(match => match.Value).Distinct().Order();

    [GeneratedRegex(@"\{f:Text ([\w.]+)\}|Texts\.(?:Get|Format)\(""([\w.]+)""|(?:RunAsync)\(""([\w.]+)""")]
    private static partial Regex UsedTexts();

    [GeneratedRegex(@"\{\d\}")]
    private static partial Regex Gaps();
}
