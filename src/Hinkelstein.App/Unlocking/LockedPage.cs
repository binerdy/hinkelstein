using CommunityToolkit.Mvvm.Input;
using Hinkelstein.App.Foundation;
using Hinkelstein.App.Frame;

namespace Hinkelstein.App.Unlocking;

public sealed partial class LockedPage(Workspace workspace) : Page
{
    public override string Title => string.Empty;

    public string DeviceName => workspace.Door!.Vault.DeviceName;

    public string Online
    {
        get
        {
            var online = workspace.Door!.Vault.Links.Where(link => workspace.Sync?.IsOnline(link.Device) == true).Select(link => link.DeviceName).ToList();
            return online.Count > 0 ? Texts.Format("locked.online", string.Join(", ", online)) : Texts.Get("locked.nobody");
        }
    }

    public override void Refresh() => this.OnPropertyChanged(nameof(this.Online));

    public override void NotePresence() => this.Refresh();

    [RelayCommand]
    private Task UnlockAsync() => workspace.UnlockAsync();

    [RelayCommand]
    private async Task RecoverAsync()
    {
        var question = new Question { Title = Texts.Get("locked.recover"), Message = Texts.Get("locked.recoverHelp"), InputLabel = Texts.Get("recovery.code") };
        if (await workspace.AskAsync(question))
        {
            await workspace.UnlockAsync(question.Input);
        }
    }
}
