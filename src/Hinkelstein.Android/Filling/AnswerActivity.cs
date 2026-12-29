using Avalonia.Android;
using Hinkelstein.App.Requests;

namespace Hinkelstein.Android.Filling;

// Opens over the app that asks, names it, and stays only until the YubiKey was touched.
internal abstract class AnswerActivity : AvaloniaActivity
{
    protected abstract string Asking { get; }

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        SecretWindow.Protect(this);
        base.OnCreate(savedInstanceState);
        if ((Avalonia.Application.Current as App.App)?.Workspace is not { Door: not null } workspace)
        {
            this.Finish();
            return;
        }

        this.Content = FillView.For(workspace, this.Asking);
        this.BackRequested += (_, back) =>
        {
            back.Handled = true;
            workspace.Dialogs.CloseAll();
            workspace.Activity.Cancel();
            this.Finish();
        };
        _ = this.AnswerAndFinishAsync(new FillDesk(workspace));
    }

    protected abstract Task AnswerAsync(FillDesk desk);

    private async Task AnswerAndFinishAsync(FillDesk desk)
    {
        await this.AnswerAsync(desk);
        this.Finish();
    }
}
