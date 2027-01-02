using Android.Content;
using Android.OS;

namespace Hinkelstein.Android;

internal sealed class ScreenLock : BroadcastReceiver
{
    public ScreenLock(Context context)
    {
        // A sleeping app hears only the last of the two, so turning on also means that the screen was off.
        using var changes = new IntentFilter(Intent.ActionScreenOff);
        changes.AddAction(Intent.ActionScreenOn);
        context.RegisterReceiver(this, changes);
    }

    public event EventHandler? Locked;

    public bool IsLocked { get; private set; }

    public override void OnReceive(Context? context, Intent? intent)
    {
        this.IsLocked = true;
        this.Locked?.Invoke(this, EventArgs.Empty);
        this.IsLocked = context?.GetSystemService(Context.PowerService) is not PowerManager { IsInteractive: true };
    }
}
