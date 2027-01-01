using Android.Content;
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
    private const int NetworkRequest = 4712;

    private TaskCompletionSource? asking;

    public static bool MayReachNetwork(Context context) =>
        !OperatingSystem.IsAndroidVersionAtLeast(37) || context.CheckSelfPermission(global::Android.Manifest.Permission.AccessLocalNetwork) == Permission.Granted;

    public async Task<bool> AskForNetworkAsync()
    {
        if (OperatingSystem.IsAndroidVersionAtLeast(37) && !MayReachNetwork(this))
        {
            if (this.asking is null)
            {
                this.asking = new TaskCompletionSource();
                this.RequestPermissions([global::Android.Manifest.Permission.AccessLocalNetwork], NetworkRequest);
            }

            await this.asking.Task;
        }

        return MayReachNetwork(this);
    }

    public override void OnRequestPermissionsResult(int requestCode, string[] permissions, Permission[] grantResults)
    {
        base.OnRequestPermissionsResult(requestCode, permissions, grantResults);
        if (requestCode == NetworkRequest)
        {
            this.StopAsking();
        }
    }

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

    protected override void OnDestroy()
    {
        this.StopAsking();
        base.OnDestroy();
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

    private void StopAsking()
    {
        var asked = this.asking;
        this.asking = null;
        asked?.TrySetResult();
    }
}
