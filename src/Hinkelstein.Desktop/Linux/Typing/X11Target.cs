using System.Runtime.InteropServices;
using System.Text;
using Hinkelstein.Desktop.Typing;

namespace Hinkelstein.Desktop.Linux.Typing;

internal sealed class X11Target : ITypingTarget
{
    private const int LongestValue = 256;
    private static readonly TimeSpan SettleTime = TimeSpan.FromMilliseconds(250);
    private static readonly TimeSpan LookAgain = TimeSpan.FromMilliseconds(50);
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(2);

    private readonly nint display;
    private readonly nuint window;

    private X11Target(nint display, nuint window)
    {
        this.display = display;
        this.window = window;
        this.Title = Text(display, window, "_NET_WM_NAME") is { Length: > 0 } title ? title : Text(display, window, "WM_NAME");

        // Holds two names, each ended by a zero.
        this.IsBrowser = Text(display, window, "WM_CLASS").Split('\0').Any(Browsers.Include);
        this.IsOurs = Number(display, window, "_NET_WM_PID") == (nuint)Environment.ProcessId;
    }

    public string Title { get; }

    public bool IsBrowser { get; }

    public bool IsOurs { get; }

    public static X11Target? InFront(nint display) => Active(display) is var window and not 0 ? new X11Target(display, window) : null;

    public async Task<bool> TypeAsync(string userName, string password)
    {
        this.Activate();
        if (!await UntilAsync(this.IsInFront))
        {
            return false;
        }

        using var keyboard = X11Keyboard.TryPrepare(this.display, userName + password);
        if (keyboard is null || !await UntilAsync(keyboard.IsFree))
        {
            return false;
        }

        await Task.Delay(SettleTime);
        if (userName.Length > 0)
        {
            if (!await keyboard.TypeAsync($"{userName}\t", this.IsInFront))
            {
                return false;
            }

            await Task.Delay(SettleTime);
        }

        var isTyped = await keyboard.TypeAsync(password, this.IsInFront);

        // The other program looks up borrowed keys only when it gets to them.
        await Task.Delay(SettleTime);
        return isTyped;
    }

    private static nuint Active(nint display) => Number(display, X11.RootOf(display), "_NET_ACTIVE_WINDOW");

    private static string Text(nint display, nuint window, string property) =>
        Read(display, window, property, (value, count) =>
        {
            var bytes = new byte[count];
            Marshal.Copy(value, bytes, 0, bytes.Length);
            return Encoding.UTF8.GetString(bytes);
        }) ?? string.Empty;

    private static nuint Number(nint display, nuint window, string property) =>
        Read(display, window, property, (value, _) => (nuint)Marshal.ReadIntPtr(value));

    private static T? Read<T>(nint display, nuint window, string property, Func<nint, int, T> convert)
    {
        var isFound = X11.GetProperty(display, window, X11.AtomOf(display, property), 0, LongestValue, 0, 0, out _, out _, out var count, out _, out var value) == 0;
        if (!isFound || value == 0)
        {
            return default;
        }

        try
        {
            return count > 0 ? convert(value, (int)count) : default;
        }
        finally
        {
            _ = X11.Free(value);
        }
    }

    private static async Task<bool> UntilAsync(Func<bool> isSo)
    {
        for (var waited = TimeSpan.Zero; waited < Patience; waited += LookAgain)
        {
            if (isSo())
            {
                return true;
            }

            await Task.Delay(LookAgain);
        }

        return false;
    }

    private bool IsInFront() => Active(this.display) == this.window;

    private void Activate()
    {
        const nint AskedByUser = 2;
        var message = new X11.Notice { Type = X11.ClientMessage, Window = this.window, Message = X11.AtomOf(this.display, "_NET_ACTIVE_WINDOW"), Format = 32, Source = AskedByUser };
        _ = X11.SendEvent(this.display, X11.RootOf(this.display), 0, X11.ForWindowManager, message);
        _ = X11.Synchronize(this.display, 0);
    }
}
