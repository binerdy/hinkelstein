using Avalonia.Android;

namespace Hinkelstein.Android;

// Knows which of our screens the user looks at.
internal sealed class Foreground : Java.Lang.Object, Application.IActivityLifecycleCallbacks
{
    private int visible;

    public event EventHandler? Left;

    public event EventHandler? Entered;

    public event EventHandler? Resumed;

    public event EventHandler? Focused;

    public AvaloniaActivity? Activity { get; private set; }

    public bool IsAway => this.visible == 0;

    public void OnActivityStarted(Activity activity)
    {
        this.Activity = activity as AvaloniaActivity ?? this.Activity;
        this.visible++;
        this.Entered?.Invoke(this, EventArgs.Empty);
    }

    public void OnActivityStopped(Activity activity)
    {
        this.visible--;
        if (this.IsAway)
        {
            this.Left?.Invoke(this, EventArgs.Empty);
        }
    }

    public void OnActivityDestroyed(Activity activity)
    {
        if (this.Activity == activity)
        {
            this.Activity = null;
        }
    }

    public void OnActivityResumed(Activity activity)
    {
        this.Activity = activity as AvaloniaActivity ?? this.Activity;
        this.Resumed?.Invoke(this, EventArgs.Empty);
    }

    public void OnWindowFocused() => this.Focused?.Invoke(this, EventArgs.Empty);

    public void OnActivityCreated(Activity activity, Bundle? savedInstanceState)
    {
    }

    public void OnActivityPaused(Activity activity)
    {
    }

    public void OnActivitySaveInstanceState(Activity activity, Bundle outState)
    {
    }
}
