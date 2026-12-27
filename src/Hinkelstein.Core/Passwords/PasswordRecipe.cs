namespace Hinkelstein.Core.Passwords;

public sealed record PasswordRecipe
{
    public const int ShortestPassword = 8;
    public const int LongestPassword = 128;
    public const string AllSymbols = "!\"#$%&'()*+,-./:;<=>?@[\\]^_`{|}~";
    public const string EasySymbols = "!#%+-_=?.";

    public int Length { get; init; } = 24;

    public bool UseUpperCase { get; init; } = true;

    public bool UseLowerCase { get; init; } = true;

    public bool UseDigits { get; init; } = true;

    public string Symbols { get; init; } = AllSymbols;
}
