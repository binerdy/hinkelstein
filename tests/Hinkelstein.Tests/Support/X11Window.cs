using System.Runtime.InteropServices;
using System.Text;
using Hinkelstein.Desktop.Linux.Typing;

namespace Hinkelstein.Tests.Support;

// A window that writes down what is typed into it.
internal sealed partial class X11Window : IAsyncDisposable
{
    private const string Library = "libX11.so.6";
    private const nint KeyPresses = 1;
    private const int MappingChanged = 34;
    private const nuint UnicodeSymbols = 0x0100_0000;

    private readonly nint display = X11.OpenDisplay(null);
    private readonly nuint window;
    private readonly StringBuilder typed = new();
    private readonly CancellationTokenSource stop = new();
    private readonly Task work;
    private int length;

    public X11Window(string title)
    {
        this.window = CreateWindow(this.display, X11.RootOf(this.display), 0, 0, 200, 100, 0, 0, 0);
        _ = StoreName(this.display, this.window, title);
        _ = SelectInput(this.display, this.window, KeyPresses);
        _ = MapWindow(this.display, this.window);
        _ = X11.Synchronize(this.display, 0);
        this.work = Task.Run(this.ReadAsync, CancellationToken.None);
    }

    public int Length => Volatile.Read(ref this.length);

    public async Task<string> CloseAsync()
    {
        await this.stop.CancelAsync();
        await this.work;
        return this.typed.ToString();
    }

    public async ValueTask DisposeAsync()
    {
        await this.CloseAsync();
        this.stop.Dispose();
        _ = X11.CloseDisplay(this.display);
    }

    [LibraryImport(Library, EntryPoint = "XSelectInput")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial int SelectInput(nint display, nuint window, nint mask);

    [LibraryImport(Library, EntryPoint = "XPending")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial int Pending(nint display);

    [LibraryImport(Library, EntryPoint = "XCreateSimpleWindow")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    private static partial nuint CreateWindow(nint display, nuint parent, int x, int y, uint width, uint height, uint border, nuint borderColor, nuint background);

    [LibraryImport(Library, EntryPoint = "XStoreName", StringMarshalling = StringMarshalling.Utf8)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    private static partial int StoreName(nint display, nuint window, string name);

    [LibraryImport(Library, EntryPoint = "XMapRaised")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    private static partial int MapWindow(nint display, nuint window);

    [LibraryImport(Library, EntryPoint = "XLookupString")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    private static unsafe partial int LookUp(X11.Notice* key, nint text, int size, out nuint symbol, nint state);

    [LibraryImport(Library, EntryPoint = "XRefreshKeyboardMapping")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    private static unsafe partial int LearnMapping(X11.Notice* change);

    private static string CharacterOf(nuint symbol) => symbol switch
    {
        0xFF09 => "\t",
        < 0x100 => ((char)symbol).ToString(),
        >= UnicodeSymbols => new Rune((int)(symbol - UnicodeSymbols)).ToString(),
        _ => string.Empty,
    };

    private async Task ReadAsync()
    {
        while (!this.stop.IsCancellationRequested)
        {
            while (Pending(this.display) > 0)
            {
                this.Read();
            }

            await Task.Delay(5, CancellationToken.None);
        }
    }

    private unsafe void Read()
    {
        _ = X11.NextEvent(this.display, out var message);
        switch (message.Type)
        {
            case MappingChanged:
                _ = LearnMapping(&message);
                break;
            case X11.KeyPress:
                _ = LookUp(&message, 0, 0, out var symbol, 0);
                this.typed.Append(CharacterOf(symbol));
                Volatile.Write(ref this.length, this.typed.Length);
                break;
        }
    }
}
