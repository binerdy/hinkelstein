using Hinkelstein.Core.Passwords;

namespace Hinkelstein.Tests;

public sealed class PasswordGeneratorTests
{
    [Fact]
    public void The_default_password_is_strong_and_uses_every_kind_of_character()
    {
        var recipe = new PasswordRecipe();
        var password = PasswordGenerator.Generate(recipe);

        Assert.Equal(24, password.Length);
        Assert.True(password.Any(char.IsUpper) && password.Any(char.IsLower) && password.Any(char.IsDigit) && !password.All(char.IsLetterOrDigit));
        Assert.InRange(PasswordGenerator.BitsOf(recipe), 157, 158);
    }

    [Fact]
    public void A_recipe_can_follow_the_rules_of_a_website()
    {
        var password = PasswordGenerator.Generate(new PasswordRecipe { Length = 12, UseUpperCase = false, Symbols = "!?" });

        Assert.Equal(12, password.Length);
        Assert.DoesNotContain(password, char.IsUpper);
        Assert.All(password.Where(character => !char.IsLetterOrDigit(character)), symbol => Assert.Contains(symbol, "!?"));
    }

    [Fact]
    public void Ten_words_are_strong_enough()
    {
        Assert.Equal(10, PasswordGenerator.GeneratePassphrase(10).Split('-').Length);
        Assert.True(PasswordGenerator.BitsOfPassphrase(10) > PasswordGenerator.StrongBits);
    }

    [Fact]
    public void Passwords_do_not_repeat() =>
        Assert.Equal(1000, Enumerable.Range(0, 1000).Select(_ => PasswordGenerator.Generate(new PasswordRecipe { Length = 10 })).Distinct().Count());
}
