using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Hinkelstein.App.Foundation;
using Hinkelstein.Core.Passwords;

namespace Hinkelstein.App.Entries;

public sealed partial class PasswordRules : ObservableObject
{
    public PasswordRules(PasswordRecipe recipe)
    {
        this.Length = recipe.Length.ToString(CultureInfo.CurrentCulture);
        this.HasLetters = recipe.UseLowerCase || recipe.UseUpperCase;
        this.HasDigits = recipe.UseDigits;
        this.HasSymbols = recipe.Symbols.Length > 0;
        this.HasOnlyEasySymbols = recipe.Symbols == PasswordRecipe.EasySymbols;
    }

    // Text instead of a number, because a half-typed number is not a length yet.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsUsable), nameof(IsStrong), nameof(Strength))]
    public partial string Length { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsUsable), nameof(IsStrong), nameof(Strength))]
    public partial bool HasLetters { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsUsable), nameof(IsStrong), nameof(Strength))]
    public partial bool HasDigits { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsUsable), nameof(IsStrong), nameof(Strength))]
    public partial bool HasSymbols { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsStrong), nameof(Strength))]
    public partial bool HasOnlyEasySymbols { get; set; }

    public bool IsUsable => this.HasUsableLength && (this.HasLetters || this.HasDigits || this.HasSymbols);

    public bool IsStrong => this.IsUsable && this.Bits >= PasswordGenerator.StrongBits;

    public string Strength => this switch
    {
        { HasUsableLength: false } => Texts.Format("generator.range", PasswordRecipe.ShortestPassword, PasswordRecipe.LongestPassword),
        { IsUsable: false } => Texts.Get("generator.empty"),
        _ => Texts.Format(this.IsStrong ? "generator.strong" : "generator.weak", (int)this.Bits),
    };

    public PasswordRecipe Recipe => new()
    {
        Length = this.LengthNumber,
        UseUpperCase = this.HasLetters,
        UseLowerCase = this.HasLetters,
        UseDigits = this.HasDigits,
        Symbols = (this.HasSymbols, this.HasOnlyEasySymbols) switch
        {
            (false, _) => string.Empty,
            (true, true) => PasswordRecipe.EasySymbols,
            _ => PasswordRecipe.AllSymbols,
        },
    };

    private double Bits => PasswordGenerator.BitsOf(this.Recipe);

    private int LengthNumber => int.TryParse(this.Length, NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite, CultureInfo.CurrentCulture, out var length) ? length : 0;

    private bool HasUsableLength => this.LengthNumber is >= PasswordRecipe.ShortestPassword and <= PasswordRecipe.LongestPassword;
}
