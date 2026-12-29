using Hinkelstein.Desktop.Typing;

namespace Hinkelstein.Desktop.Linux.Typing;

internal sealed class X11Typing : ITypingSystem
{
    private readonly nint display;

    private X11Typing(nint display) => this.display = display;

    // To be called after Avalonia has started, which keeps X11 from ending the app when a window closes at the wrong moment.
    // Wayland tells no program which window is in front, so a password could end up anywhere.
    public static X11Typing? TryOpen()
    {
        if (!OperatingSystem.IsLinux() || !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY")))
        {
            return null;
        }

        try
        {
            return X11.OpenDisplay(null) is var display and not 0 ? new X11Typing(display) : null;
        }
        catch (DllNotFoundException)
        {
            return null;
        }
    }

    public IDisposable Listen(Action pressed) => new X11Shortcut(pressed);

    public ITypingTarget? InFront() => X11Target.InFront(this.display);
}
