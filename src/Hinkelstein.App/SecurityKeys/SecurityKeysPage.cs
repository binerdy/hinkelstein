using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hinkelstein.App.Foundation;
using Hinkelstein.App.Frame;
using Hinkelstein.App.Welcome;

namespace Hinkelstein.App.SecurityKeys;

public sealed partial class SecurityKeysPage(Workspace workspace) : Page
{
    public override string Title => Texts.Get("keys.title");

    [ObservableProperty]
    public partial IReadOnlyList<SecurityKeyRow> Keys { get; private set; } = [];

    [ObservableProperty]
    public partial bool HasTooFewKeys { get; private set; }

    public override void Refresh()
    {
        var keys = workspace.Open.Keys;
        this.Keys = [.. keys.YubiKeys.Select(slot => new SecurityKeyRow(slot, keys.YubiKeys.Count > 1))];
        this.HasTooFewKeys = keys.HasTooFewKeys;
    }

    [RelayCommand]
    private async Task AddAsync()
    {
        var question = new Question
        {
            Title = Texts.Get("keys.add"),
            Message = Texts.Get("keys.addHelp"),
            InputLabel = Texts.Get("name"),
            Input = Texts.Format("keys.defaultName", this.Keys.Count + 1),
            Accept = Texts.Get("next"),
        };
        var isAdded = await workspace.ConfirmAsync(question, async (confirmation, cancellation) =>
        {
            if (!await workspace.Dialogs.AskAsync(new Question { Title = Texts.Get("keys.swap"), Message = Texts.Get("keys.swapHelp"), Accept = Texts.Get("next") }, cancellation))
            {
                throw new OperationCanceledException(cancellation);
            }

            await workspace.Open.Keys.AddAsync(question.Input, workspace.SecurityKey, confirmation, cancellation);
        });
        if (isAdded)
        {
            workspace.TrustYubiKeyAgain();
            workspace.Activity.Tell(Texts.Get("keys.added"));
        }
    }

    [RelayCommand]
    private async Task RotateAsync(SecurityKeyRow row)
    {
        if (await workspace.ConfirmAsync(
            new Question { Title = Texts.Format("keys.rotate", row.Name), Message = Texts.Get("keys.rotateHelp"), Accept = Texts.Get("next") },
            (confirmation, cancellation) => workspace.Open.Keys.RotateAsync(row.Slot.Id, workspace.SecurityKey, confirmation, cancellation)))
        {
            workspace.Activity.Tell(Texts.Get("keys.rotated"));
        }
    }

    [RelayCommand]
    private async Task RenameAsync(SecurityKeyRow row)
    {
        var question = new Question { Title = Texts.Get("keys.rename"), InputLabel = Texts.Get("name"), Input = row.Name, Accept = Texts.Get("save") };
        if (await workspace.AskAsync(question) && question.Input.Trim().Length > 0)
        {
            workspace.Change(vault => vault.Keys.Rename(row.Slot.Id, question.Input));
        }
    }

    [RelayCommand]
    private Task RemoveAsync(SecurityKeyRow row) => workspace.ConfirmAsync(
        new Question { Title = Texts.Format("keys.remove", row.Name), Message = Texts.Get("keys.removeHelp"), Accept = Texts.Get("remove"), IsDestructive = true },
        confirmation => workspace.Open.Keys.Remove(row.Slot.Id, confirmation));

    [RelayCommand]
    private async Task ReplaceRecoveryCodeAsync()
    {
        var code = string.Empty;
        if (await workspace.ConfirmAsync(
            new Question { Title = Texts.Get("recovery.replace"), Message = Texts.Get("recovery.replaceHelp"), Accept = Texts.Get("next"), IsDestructive = true },
            confirmation => code = workspace.Open.Keys.ReplaceRecoveryCode(confirmation)))
        {
            workspace.Navigator.Go(new RecoveryCodePage(workspace, code, workspace.Navigator.Back));
        }
    }
}
