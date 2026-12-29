using System.Runtime.InteropServices;

namespace Hinkelstein.Desktop.Linux.Typing;

// The one request needed of the XTEST extension. Its own library is not installed everywhere, but this one is part of X11.
internal sealed unsafe partial class FakeKeys : IDisposable
{
    private const string Library = "libxcb.so.1";
    private const byte FakeInput = 2;
    private const byte KeyPress = 2;
    private const byte KeyRelease = 3;
    private const int PresentOffset = 8;

    private readonly nint connection;
    private readonly Extension* extension = (Extension*)NativeMemory.AllocZeroed((nuint)sizeof(Extension));

    private FakeKeys(nint connection)
    {
        this.connection = connection;
        this.extension->Name = Marshal.StringToCoTaskMemUTF8("XTEST");
    }

    private bool IsSupported => HasError(this.connection) == 0 && GetExtension(this.connection, this.extension) is var reply and not 0 && Marshal.ReadByte(reply, PresentOffset) != 0;

    public static FakeKeys? TryOpen()
    {
        var keys = new FakeKeys(Connect(0, 0));
        if (keys.IsSupported)
        {
            return keys;
        }

        keys.Dispose();
        return null;
    }

    // Pressed in this order and released in reverse.
    public void Press(IReadOnlyList<byte> keys)
    {
        foreach (var key in keys)
        {
            this.Send(KeyPress, key);
        }

        foreach (var key in keys.Reverse())
        {
            this.Send(KeyRelease, key);
        }

        _ = Flush(this.connection);
    }

    public void Dispose()
    {
        Disconnect(this.connection);
        Marshal.FreeCoTaskMem(this.extension->Name);
        NativeMemory.Free(this.extension);
    }

    [LibraryImport(Library, EntryPoint = "xcb_connect")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    private static partial nint Connect(nint name, nint screen);

    [LibraryImport(Library, EntryPoint = "xcb_disconnect")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    private static partial void Disconnect(nint connection);

    [LibraryImport(Library, EntryPoint = "xcb_connection_has_error")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    private static partial int HasError(nint connection);

    [LibraryImport(Library, EntryPoint = "xcb_get_extension_data")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    private static partial nint GetExtension(nint connection, Extension* extension);

    [LibraryImport(Library, EntryPoint = "xcb_send_request")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    private static partial uint SendRequest(nint connection, int flags, Part* parts, Request* request);

    [LibraryImport(Library, EntryPoint = "xcb_flush")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    private static partial int Flush(nint connection);

    private void Send(byte type, byte key)
    {
        // The library writes a header of its own into the two parts before the ones it is given.
        const int PartsBefore = 2;
        var input = new Input { Type = type, Key = key };
        var parts = stackalloc Part[PartsBefore + 1];
        parts[PartsBefore] = new Part { Start = (nint)(&input), Length = (nuint)sizeof(Input) };
        var request = new Request { Parts = 1, Extension = this.extension, Kind = FakeInput, HasNoReply = 1 };
        _ = SendRequest(this.connection, 0, parts + PartsBefore, &request);
    }

    // The library numbers the extension itself, in the space after the name.
    [StructLayout(LayoutKind.Sequential, Size = 16)]
    private struct Extension
    {
        public nint Name;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Part
    {
        public nint Start;
        public nuint Length;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Request
    {
        public nuint Parts;
        public Extension* Extension;
        public byte Kind;
        public byte HasNoReply;
    }

    [StructLayout(LayoutKind.Explicit, Size = 36)]
    private struct Input
    {
        [FieldOffset(4)]
        public byte Type;

        [FieldOffset(5)]
        public byte Key;
    }
}
