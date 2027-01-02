using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hinkelstein.App.Foundation;
using Hinkelstein.App.Frame;

namespace Hinkelstein.App.Welcome;

public sealed partial class RecoveryCodePage(Workspace workspace, string code, Action done) : Page
{
    private const int CheckedCharacters = 4;

    public override string Title => Texts.Get("recovery.title");

    // Fetching paper and writing down the code takes a while.
    public override TimeSpan? Patience => TimeSpan.FromMinutes(15);

    public string Code { get; } = code;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsWrittenDown))]
    public partial string LastCharacters { get; set; } = string.Empty;

    // Typing the end of the code proves that it was written down.
    public bool IsWrittenDown => this.LastCharacters.Trim().Equals(this.Code[^CheckedCharacters..], StringComparison.OrdinalIgnoreCase);

    // The code opens everything, so it must not wait here for the next person.
    public override void Forget() => workspace.Lock();

    [RelayCommand]
    private void Finish()
    {
        if (this.IsWrittenDown)
        {
            done();
        }
        else
        {
            workspace.Activity.Warn(Texts.Get("recovery.wrongEnd"));
        }
    }
}
