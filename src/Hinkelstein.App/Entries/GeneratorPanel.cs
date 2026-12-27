using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hinkelstein.App.Foundation;
using Hinkelstein.Core.Passwords;

namespace Hinkelstein.App.Entries;

public sealed partial class GeneratorPanel : ObservableObject
{
    private const string AllSymbols = "!\"#$%&'()*+,-./:;<=>?@[\\]^_`{|}~";
    private const string EasySymbols = "!#%+-_=?.";
    private const int DefaultWords = 10;

    public GeneratorPanel() => this.Generate();

    [ObservableProperty]
    public partial bool IsPassphrase { get; set; }

    [ObservableProperty]
    public partial int Length { get; set; } = new PasswordRecipe().Length;

    [ObservableProperty]
    public partial int Words { get; set; } = DefaultWords;

    [ObservableProperty]
    public partial bool HasLetters { get; set; } = true;

    [ObservableProperty]
    public partial bool HasDigits { get; set; } = true;

    [ObservableProperty]
    public partial bool HasSymbols { get; set; } = true;

    [ObservableProperty]
    public partial bool HasOnlyEasySymbols { get; set; }

    [ObservableProperty]
    public partial string Result { get; private set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Strength), nameof(IsStrong))]
    public partial double Bits { get; private set; }

    public bool IsStrong => this.Bits >= PasswordGenerator.StrongBits;

    public string Strength => Texts.Format(this.IsStrong ? "generator.strong" : "generator.weak", (int)this.Bits);

    private PasswordRecipe Recipe => new()
    {
        Length = this.Length,
        UseUpperCase = this.HasLetters,
        UseLowerCase = this.HasLetters || !(this.HasDigits || this.HasSymbols),
        UseDigits = this.HasDigits,
        Symbols = (this.HasSymbols, this.HasOnlyEasySymbols) switch
        {
            (false, _) => string.Empty,
            (true, true) => EasySymbols,
            _ => AllSymbols,
        },
    };

    [RelayCommand]
    public void Generate()
    {
        this.Result = this.IsPassphrase ? PasswordGenerator.GeneratePassphrase(this.Words) : PasswordGenerator.Generate(this.Recipe);
        this.Bits = this.IsPassphrase ? PasswordGenerator.BitsOfPassphrase(this.Words) : PasswordGenerator.BitsOf(this.Recipe);
    }

    partial void OnIsPassphraseChanged(bool value) => this.Generate();

    partial void OnLengthChanged(int value) => this.Generate();

    partial void OnWordsChanged(int value) => this.Generate();

    partial void OnHasLettersChanged(bool value) => this.Generate();

    partial void OnHasDigitsChanged(bool value) => this.Generate();

    partial void OnHasSymbolsChanged(bool value) => this.Generate();

    partial void OnHasOnlyEasySymbolsChanged(bool value) => this.Generate();
}
