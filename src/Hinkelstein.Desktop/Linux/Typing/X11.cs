using System.Runtime.InteropServices;

namespace Hinkelstein.Desktop.Linux.Typing;

// The part of Xlib that is needed here. An unsigned long of C is as wide as a pointer on Linux, hence nuint.
internal static partial class X11
{
    public const int KeyPress = 2;
    public const int KeyRelease = 3;
    public const int ClientMessage = 33;
    public const uint Shift = 1;
    public const uint CapsLock = 2;
    public const uint Control = 4;
    public const uint Alt = 8;
    public const uint NumLock = 16;
    public const uint CoreKeyboard = 0x100;
    public const int Asynchronous = 1;
    public const nint ForWindowManager = 0x180000;

    private const string Library = "libX11.so.6";

    [LibraryImport(Library, EntryPoint = "XOpenDisplay", StringMarshalling = StringMarshalling.Utf8)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    public static partial nint OpenDisplay(string? name);

    [LibraryImport(Library, EntryPoint = "XCloseDisplay")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    public static partial int CloseDisplay(nint display);

    [LibraryImport(Library, EntryPoint = "XDefaultRootWindow")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    public static partial nuint RootOf(nint display);

    [LibraryImport(Library, EntryPoint = "XInternAtom", StringMarshalling = StringMarshalling.Utf8)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    public static partial nuint AtomOf(nint display, string name, int isOnlyLookedUp = 0);

    [LibraryImport(Library, EntryPoint = "XGetWindowProperty")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    public static partial int GetProperty(nint display, nuint window, nuint property, nint offset, nint length, int delete, nuint wantedType, out nuint type, out int format, out nuint count, out nuint remaining, out nint value);

    [LibraryImport(Library, EntryPoint = "XFree")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    public static partial int Free(nint data);

    [LibraryImport(Library, EntryPoint = "XSendEvent")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    public static partial int SendEvent(nint display, nuint window, int propagate, nint mask, in Notice message);

    [LibraryImport(Library, EntryPoint = "XNextEvent")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    public static partial int NextEvent(nint display, out Notice message);

    [LibraryImport(Library, EntryPoint = "XSync")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    public static partial int Synchronize(nint display, int discard);

    [LibraryImport(Library, EntryPoint = "XGrabKey")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    public static partial int GrabKey(nint display, int key, uint modifiers, nuint window, int ownerEvents, int pointerMode, int keyboardMode);

    [LibraryImport(Library, EntryPoint = "XKeysymToKeycode")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    public static partial byte KeyOf(nint display, nuint symbol);

    [LibraryImport(Library, EntryPoint = "XkbKeycodeToKeysym")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    public static partial nuint SymbolOf(nint display, byte key, int group, int level);

    [LibraryImport(Library, EntryPoint = "XDisplayKeycodes")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    public static partial int GetKeyRange(nint display, out int first, out int last);

    [LibraryImport(Library, EntryPoint = "XGetKeyboardMapping")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    public static partial nint GetMapping(nint display, byte first, int count, out int symbolsPerKey);

    [LibraryImport(Library, EntryPoint = "XChangeKeyboardMapping")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    public static partial int ChangeMapping(nint display, int first, int symbolsPerKey, [In] nuint[] symbols, int count);

    [LibraryImport(Library, EntryPoint = "XkbGetState")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    public static partial int GetKeyboardState(nint display, uint device, out KeyboardState state);

    [LibraryImport(Library, EntryPoint = "XkbLockModifiers")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    public static partial int LockModifiers(nint display, uint device, uint affected, uint values);

    [LibraryImport(Library, EntryPoint = "XkbSetDetectableAutoRepeat")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    public static partial int TellRepeatsApart(nint display, int isWanted, out int isSupported);

    // XEvent is a union of 24 longs. Only the client message is written here, and of the others only the type is read.
    [StructLayout(LayoutKind.Explicit, Size = 192)]
    public struct Notice
    {
        [FieldOffset(0)]
        public int Type;

        [FieldOffset(32)]
        public nuint Window;

        [FieldOffset(40)]
        public nuint Message;

        [FieldOffset(48)]
        public int Format;

        [FieldOffset(56)]
        public nint Source;
    }

    [StructLayout(LayoutKind.Explicit, Size = 18)]
    public struct KeyboardState
    {
        [FieldOffset(0)]
        public byte Group;

        [FieldOffset(7)]
        public byte Pressed;

        [FieldOffset(9)]
        public byte Locked;
    }
}
