using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hinkelstein.App.Foundation;
using Hinkelstein.Core.Passwords;

namespace Hinkelstein.App.Entries;

public sealed partial class FieldRow(string label, string value, bool isSecret, Action<UseKind> used, SecretClipboard clipboard, Activity activity) : ObservableObject
{
    private const string Hidden = "••••••••••••";

    public string Label => label;

    public bool IsSecret => isSecret;

    public string Shown => isSecret && !this.IsRevealed ? Hidden : value;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Shown))]
    public partial bool IsRevealed { get; private set; }

    [RelayCommand]
    private void Reveal()
    {
        this.IsRevealed = !this.IsRevealed;
        if (this.IsRevealed)
        {
            used(UseKind.Revealed);
        }
    }

    [RelayCommand]
    private async Task CopyAsync()
    {
        await clipboard.CopyAsync(value);
        if (isSecret)
        {
            used(UseKind.Copied);
        }

        activity.Tell(Texts.Format("entry.copied", label, (int)SecretClipboard.Lifetime.TotalSeconds));
    }
}
