using Hinkelstein.App.Foundation;
using Hinkelstein.App.Frame;

namespace Hinkelstein.App.Welcome;

// Remembers until the code is on paper, so an interruption cannot leave the user without one.
internal sealed class RecoveryCodeDesk(Workspace workspace)
{
    public async Task ReplaceAsync()
    {
        var code = string.Empty;
        if (await workspace.ConfirmAsync(
            new Question { Title = Texts.Get("recovery.replace"), Message = Texts.Get("recovery.replaceHelp"), Accept = Texts.Get("next"), IsDestructive = true },
            confirmation => code = workspace.Open.Keys.ReplaceRecoveryCode(confirmation)))
        {
            workspace.Navigator.Go(this.Show(code, workspace.Navigator.Back));
        }
    }

    public RecoveryCodePage Show(string code, Action done)
    {
        this.Remember(isMissing: true);
        return new RecoveryCodePage(workspace, code, () =>
        {
            this.Remember(isMissing: false);
            done();
        });
    }

    private void Remember(bool isMissing) => workspace.ChangeSettings(settings => settings with { IsRecoveryCodeMissing = isMissing });
}
