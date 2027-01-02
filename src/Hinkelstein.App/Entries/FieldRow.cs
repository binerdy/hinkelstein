using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hinkelstein.Core.Passwords;

namespace Hinkelstein.App.Entries;

// Without a value, the YubiKey has to open the entry first. That fills in the value, or returns false if the user changed their mind.
public sealed partial class FieldRow(string name, string label, bool isSecret, Func<UseKind, Task<bool>> open, Func<string, string, Task> copy) : ObservableObject
{
    private const string Hidden = "••••••••••••";

    public string Name => name;

    public string Label => label;

    public bool IsSecret => isSecret;

    public bool CanReveal => isSecret || this.Value is null;

    public string Shown => this.Value is null || (isSecret && !this.IsRevealed) ? Hidden : this.Value;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Shown), nameof(CanReveal))]
    public partial string? Value { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Shown))]
    public partial bool IsRevealed { get; private set; }

    public void Fill(string? value)
    {
        this.Value = value;
        this.IsRevealed &= value is not null;
    }

    [RelayCommand]
    private async Task RevealAsync()
    {
        if (this.Value is not null || await open(UseKind.Revealed))
        {
            this.IsRevealed = !this.IsRevealed;
        }
    }

    [RelayCommand]
    private async Task CopyAsync()
    {
        if (this.Value is not null || await open(UseKind.Copied))
        {
            await copy(label, this.Value ?? string.Empty);
        }
    }
}
