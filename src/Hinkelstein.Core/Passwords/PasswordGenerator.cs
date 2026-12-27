using System.Security.Cryptography;

namespace Hinkelstein.Core.Passwords;

public static class PasswordGenerator
{
    // Quantum computers halve the strength of a secret at best, so 128 bits remain comfortable only with some reserve.
    public const double StrongBits = 128;

    private const string UpperCase = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
    private const string LowerCase = "abcdefghijklmnopqrstuvwxyz";
    private const string Digits = "0123456789";

    public static string Generate(PasswordRecipe recipe)
    {
        var sets = SetsOf(recipe);
        var alphabet = string.Concat(sets);
        var length = Math.Clamp(recipe.Length, PasswordRecipe.ShortestPassword, PasswordRecipe.LongestPassword);

        // Drawing again until every kind of character appears keeps all valid passwords equally likely.
        while (true)
        {
            var password = RandomNumberGenerator.GetString(alphabet, length);
            if (sets.All(set => password.AsSpan().IndexOfAny(set) >= 0))
            {
                return password;
            }
        }
    }

    public static double BitsOf(PasswordRecipe recipe) =>
        Math.Clamp(recipe.Length, PasswordRecipe.ShortestPassword, PasswordRecipe.LongestPassword)
        * Math.Log2(SetsOf(recipe).Sum(set => set.Length));

    private static List<string> SetsOf(PasswordRecipe recipe)
    {
        List<string> sets =
        [
            recipe.UseUpperCase ? UpperCase : string.Empty,
            recipe.UseLowerCase ? LowerCase : string.Empty,
            recipe.UseDigits ? Digits : string.Empty,
            new([.. recipe.Symbols.Where(symbol => !char.IsLetterOrDigit(symbol)).Distinct()]),
        ];
        sets.RemoveAll(set => set.Length == 0);
        return sets.Count > 0 ? sets : [LowerCase];
    }
}
