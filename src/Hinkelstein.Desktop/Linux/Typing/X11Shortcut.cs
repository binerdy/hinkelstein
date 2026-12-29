namespace Hinkelstein.Desktop.Linux.Typing;

// Ctrl+Alt+H, wherever the user is.
internal sealed class X11Shortcut : IDisposable
{
    private const nuint LetterH = 'h';

    // To X11, a shortcut with Caps Lock or Num Lock on is another shortcut.
    private static readonly uint[] Locks = [0, X11.CapsLock, X11.NumLock, X11.CapsLock | X11.NumLock];

    private volatile bool isOver;

    public X11Shortcut(Action pressed)
    {
        var thread = new Thread(() => this.Listen(pressed)) { IsBackground = true, Name = "Shortcut" };
        thread.Start();
    }

    // The thread itself ends with the app, for nothing can wake it up from outside.
    public void Dispose() => this.isOver = true;

    private void Listen(Action pressed)
    {
        var display = X11.OpenDisplay(null);
        if (display == 0)
        {
            return;
        }

        _ = X11.TellRepeatsApart(display, 1, out _);
        foreach (var locks in Locks)
        {
            _ = X11.GrabKey(display, X11.KeyOf(display, LetterH), X11.Control | X11.Alt | locks, X11.RootOf(display), 0, X11.Asynchronous, X11.Asynchronous);
        }

        var isHeld = false;
        while (!this.isOver)
        {
            _ = X11.NextEvent(display, out var message);
            if (message.Type == X11.KeyPress && !isHeld && !this.isOver)
            {
                pressed();
            }

            isHeld = message.Type switch
            {
                X11.KeyPress => true,
                X11.KeyRelease => false,
                _ => isHeld,
            };
        }

        _ = X11.CloseDisplay(display);
    }
}
