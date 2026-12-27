using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Hinkelstein.App.Foundation;

public sealed partial class Question : ObservableObject
{
    private readonly TaskCompletionSource<bool> answer = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public required string Title { get; init; }

    public string Message { get; init; } = string.Empty;

    public string Code { get; init; } = string.Empty;

    public string QrCode { get; init; } = string.Empty;

    public string InputLabel { get; init; } = string.Empty;

    public bool HasInput => this.InputLabel.Length > 0;

    public bool IsSecret { get; init; }

    public char SecretCharacter => this.IsSecret ? '●' : '\0';

    public IReadOnlyList<Choice> Choices { get; init; } = [];

    // With an input next to them, the choices can be searched.
    public IReadOnlyList<Choice> VisibleChoices => [.. this.Choices.Where(choice => !this.HasInput || $"{choice.Title} {choice.Detail}".Contains(this.Input.Trim(), StringComparison.CurrentCultureIgnoreCase))];

    public bool HasChoices => this.Choices.Count > 0;

    public string Accept { get; init; } = Texts.Get("ok");

    public bool CanAccept { get; init; } = true;

    public string Refuse { get; init; } = Texts.Get("cancel");

    public bool IsDestructive { get; init; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(VisibleChoices))]
    public partial string Input { get; set; } = string.Empty;

    [ObservableProperty]
    public partial Choice? Chosen { get; set; }

    internal Task<bool> Answer => this.answer.Task;

    public Question Again() => new()
    {
        Title = this.Title,
        Message = this.Message,
        QrCode = this.QrCode,
        Accept = this.Accept,
        Refuse = this.Refuse,
    };

    [RelayCommand]
    public void Yes()
    {
        if (!this.HasChoices || this.Chosen is not null)
        {
            this.answer.TrySetResult(true);
        }
    }

    [RelayCommand]
    public void No() => this.answer.TrySetResult(false);
}
