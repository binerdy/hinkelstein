using System.Runtime.InteropServices;

namespace Hinkelstein.Desktop.Windows;

internal static partial class NativeMethods
{
    public const int HotKeyMessage = 0x0312;
    public const int QuitMessage = 0x0012;
    public const uint Alt = 1;
    public const uint Control = 2;
    public const uint NoRepeat = 0x4000;
    public const uint KeyUp = 2;
    public const uint Unicode = 4;

    [LibraryImport("user32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool RegisterHotKey(nint window, int id, uint modifiers, uint key);

    [LibraryImport("user32.dll", EntryPoint = "GetMessageW")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static partial int GetMessage(out Message message, nint window, uint first, uint last);

    [LibraryImport("user32.dll", EntryPoint = "PostThreadMessageW")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool PostThreadMessage(uint thread, uint message, nint first, nint second);

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static partial uint GetCurrentThreadId();

    [LibraryImport("cfgmgr32.dll", EntryPoint = "CM_Get_Device_ID_List_SizeW", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static partial uint GetDeviceListSize(out uint size, string filter, uint flags);

    [LibraryImport("cfgmgr32.dll", EntryPoint = "CM_Get_Device_ID_ListW", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static partial uint GetDeviceList(string filter, [Out] char[] list, uint size, uint flags);

    [LibraryImport("cfgmgr32.dll", EntryPoint = "CM_Locate_DevNodeW", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static partial uint LocateDevice(out uint node, string device, uint flags);

    [LibraryImport("cfgmgr32.dll", EntryPoint = "CM_Get_DevNode_Registry_PropertyW")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static partial uint GetDeviceProperty(uint node, uint property, nint type, Span<byte> value, ref uint size, uint flags);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static partial nint GetForegroundWindow();

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool SetForegroundWindow(nint window);

    [LibraryImport("user32.dll", EntryPoint = "GetWindowTextW", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static partial int GetWindowText(nint window, [Out] char[] text, int size);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static partial uint GetWindowThreadProcessId(nint window, out int process);

    [LibraryImport("user32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static partial uint SendInput(uint count, [In] Input[] inputs, int size);

    [LibraryImport("wintrust.dll", EntryPoint = "WinVerifyTrust")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static partial int VerifyTrust(nint window, in Guid action, ref Trust trust);

    [LibraryImport("wintrust.dll", EntryPoint = "WTHelperProvDataFromStateData")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static partial nint GetTrustProvider(nint state);

    [LibraryImport("wintrust.dll", EntryPoint = "WTHelperGetProvSignerFromChain")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static partial nint GetTrustSigner(nint provider, uint signer, [MarshalAs(UnmanagedType.Bool)] bool isCounterSigner, uint counterSigner);

    [LibraryImport("wintrust.dll", EntryPoint = "WTHelperGetProvCertFromChain")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static partial nint GetTrustCertificate(nint signer, uint certificate);

    [StructLayout(LayoutKind.Sequential)]
    public struct Trust
    {
        public uint Size;
        public nint PolicyData;
        public nint SubjectData;
        public uint Dialog;
        public uint Revocation;
        public uint Subject;
        public nint File;
        public uint Action;
        public nint State;
        public nint Address;
        public uint Flags;
        public uint Context;
        public nint Settings;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct TrustFile
    {
        public uint Size;
        public nint Path;
        public nint Handle;
        public nint KnownSubject;
    }

    // Only the start of the C structure; nothing after it is read.
    [StructLayout(LayoutKind.Sequential)]
    public struct TrustCertificate
    {
        public uint Size;
        public nint Certificate;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Message
    {
        public nint Window;
        public uint Id;
        public nint First;
        public nint Second;
        public uint Time;
        public int X;
        public int Y;
    }

    // The union of the C header is as large as its mouse part, hence the padding.
    [StructLayout(LayoutKind.Sequential)]
    public struct Input
    {
        public uint Type;
        public KeyboardInput Keyboard;
        public ulong Padding;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct KeyboardInput
    {
        public ushort Key;
        public ushort Scan;
        public uint Flags;
        public uint Time;
        public nint ExtraInfo;
    }
}
