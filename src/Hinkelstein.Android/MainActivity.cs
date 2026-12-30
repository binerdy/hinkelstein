using Android.Content.PM;
using Android.Views;
using Avalonia.Android;

namespace Hinkelstein.Android;

[Activity(
    Name = "io.github.binerdy.hinkelstein.MainActivity",
    Exported = true,
    MainLauncher = true,
    LaunchMode = LaunchMode.SingleTask,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.UiMode | ConfigChanges.Keyboard | ConfigChanges.KeyboardHidden | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density,
    WindowSoftInputMode = SoftInput.AdjustResize)]
public sealed class MainActivity : AvaloniaMainActivity
{
    public override void OnWindowFocusChanged(bool hasFocus)
    {
        base.OnWindowFocusChanged(hasFocus);
        if (hasFocus)
        {
            (this.Application as HinkelsteinApplication)?.Foreground?.OnWindowFocused();
        }
    }

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        SecretWindow.Protect(this);
        base.OnCreate(savedInstanceState);
        this.BackRequested += (_, back) => back.Handled = GoBack();
    }

    protected override void OnRestart()
    {
        base.OnRestart();
        (Avalonia.Application.Current as App.App)?.ShowAgain();
    }

    private static bool GoBack()
    {
        if ((Avalonia.Application.Current as App.App)?.Workspace is not { } workspace)
        {
            return false;
        }

        if (workspace.Dialogs.Current is { } question)
        {
            question.No();
            return true;
        }

        var canGoBack = workspace.Navigator.CanGoBack;
        workspace.Navigator.Back();
        return canGoBack;
    }
}
