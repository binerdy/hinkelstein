namespace Hinkelstein.Desktop.Windows;

// Ctrl+Alt+H, wherever the user is.
internal sealed class HotKey : IDisposable
{
    private const uint KeyH = 0x48;

    private uint threadId;

    public HotKey(Action pressed)
    {
        var thread = new Thread(() => this.Listen(pressed)) { IsBackground = true, Name = "Hotkey" };
        thread.Start();
    }

    public void Dispose() => NativeMethods.PostThreadMessage(this.threadId, NativeMethods.QuitMessage, 0, 0);

    private void Listen(Action pressed)
    {
        this.threadId = NativeMethods.GetCurrentThreadId();
        if (!NativeMethods.RegisterHotKey(0, 1, NativeMethods.Control | NativeMethods.Alt | NativeMethods.NoRepeat, KeyH))
        {
            return;
        }

        while (NativeMethods.GetMessage(out var message, 0, 0, 0) > 0)
        {
            if (message.Id == NativeMethods.HotKeyMessage)
            {
                pressed();
            }
        }
    }
}
