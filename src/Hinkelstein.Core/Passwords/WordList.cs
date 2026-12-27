namespace Hinkelstein.Core.Passwords;

// Pronounceable made-up words: four letters each, consonant and vowel in turn. No language, no licence, no download.
internal static class WordList
{
    private const string Consonants = "bdfghjklmnprstvwz";
    private const string Vowels = "aeiou";

    public static IReadOnlyList<string> Words { get; } =
        [.. from first in Consonants
            from second in Vowels
            from third in Consonants
            from fourth in Vowels
            select new string([first, second, third, fourth])];
}
