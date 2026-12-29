using System.Runtime.InteropServices;
using Hinkelstein.Desktop.Linux.Typing;

namespace Hinkelstein.Tests.Support;

// The least that a window manager does: new windows come to the front, and those that ask for it.
internal sealed partial class X11Manager : IAsyncDisposable
{
    private const string Library = "libX11.so.6";
    private const int Mapped = 19;
    private const nint ChangesOfWindows = 0x80000;
    private const nuint WindowType = 33;

    private readonly nint display = X11.OpenDisplay(null);
    private readonly nuint root;
    private readonly nuint active;
    private readonly CancellationTokenSource stop = new();
    private readonly Task work;

    public unsafe X11Manager()
    {
        // Avalonia does the same in the app. Otherwise X11 ends the whole program when a window closes at the wrong moment.
        _ = HandleErrors(&Ignore);
        this.root = X11.RootOf(this.display);
        this.active = X11.AtomOf(this.display, "_NET_ACTIVE_WINDOW");
        _ = X11Window.SelectInput(this.display, this.root, ChangesOfWindows);
        _ = X11.Synchronize(this.display, 0);
        this.work = Task.Run(this.ManageAsync, CancellationToken.None);
    }

    public async ValueTask DisposeAsync()
    {
        await this.stop.CancelAsync();
        await this.work;
        this.stop.Dispose();
        _ = X11.CloseDisplay(this.display);
    }

    [LibraryImport(Library, EntryPoint = "XSetErrorHandler")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    private static unsafe partial nint HandleErrors(delegate* unmanaged<nint, nint, int> handler);

    [UnmanagedCallersOnly]
    private static int Ignore(nint display, nint error) => 0;

    [LibraryImport(Library, EntryPoint = "XSetInputFocus")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    private static partial int Focus(nint display, nuint window, int fallback, nuint time);

    [LibraryImport(Library, EntryPoint = "XChangeProperty")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    private static partial int WriteProperty(nint display, nuint window, nuint property, nuint type, int format, int mode, in nuint value, int count);

    private async Task ManageAsync()
    {
        while (!this.stop.IsCancellationRequested)
        {
            while (X11Window.Pending(this.display) > 0)
            {
                _ = X11.NextEvent(this.display, out var message);
                if (message.Type == Mapped)
                {
                    this.BringToFront(message.Message);
                }
                else if (message.Type == X11.ClientMessage && message.Message == this.active)
                {
                    this.BringToFront(message.Window);
                }
            }

            await Task.Delay(5, CancellationToken.None);
        }
    }

    private void BringToFront(nuint window)
    {
        _ = Focus(this.display, window, 1, 0);
        _ = WriteProperty(this.display, this.root, this.active, WindowType, 32, 0, window, 1);
        _ = X11.Synchronize(this.display, 0);
    }
}
