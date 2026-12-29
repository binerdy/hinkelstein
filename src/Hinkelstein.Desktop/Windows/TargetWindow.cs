using System.Diagnostics;

namespace Hinkelstein.Desktop.Windows;

// The window that was in front when the user pressed the shortcut.
internal sealed class TargetWindow
{
    private const int LongestTitle = 256;
    private const uint KeyboardType = 1;
    private const ushort TabKey = 9;
    private static readonly TimeSpan SettleTime = TimeSpan.FromMilliseconds(250);
    private static readonly HashSet<string> Browsers =
    [
        with(StringComparer.OrdinalIgnoreCase),
        "chrome", "msedge", "firefox", "brave", "opera", "vivaldi", "arc", "librewolf", "iexplore",
    ];

    private readonly nint handle;

    private TargetWindow(nint handle)
    {
        this.handle = handle;
        var text = new char[LongestTitle];
        this.Title = new string(text, 0, NativeMethods.GetWindowText(handle, text, text.Length));
        _ = NativeMethods.GetWindowThreadProcessId(handle, out var id);
        using var process = Process.GetProcessById(id);
        this.IsBrowser = Browsers.Contains(process.ProcessName);
        this.IsOurs = id == Environment.ProcessId;
    }

    public string Title { get; }

    public bool IsBrowser { get; }

    public bool IsOurs { get; }

    public static TargetWindow? InFront() => NativeMethods.GetForegroundWindow() is var window and not 0 ? new TargetWindow(window) : null;

    // Never presses Enter, so the user sees where the text went before anything is sent.
    public async Task<bool> TypeAsync(string userName, string password)
    {
        NativeMethods.SetForegroundWindow(this.handle);
        await Task.Delay(SettleTime);
        if (!this.IsInFront())
        {
            return false;
        }

        Send([.. userName.SelectMany(PressCharacter), .. userName.Length > 0 ? PressKey(TabKey) : []]);
        await Task.Delay(SettleTime);
        if (!this.IsInFront())
        {
            return false;
        }

        Send([.. password.SelectMany(PressCharacter)]);
        return true;
    }

    private static void Send(NativeMethods.Input[] inputs) =>
        _ = NativeMethods.SendInput((uint)inputs.Length, inputs, System.Runtime.InteropServices.Marshal.SizeOf<NativeMethods.Input>());

    private static NativeMethods.Input[] PressCharacter(char character) =>
        [Press(0, character, NativeMethods.Unicode), Press(0, character, NativeMethods.Unicode | NativeMethods.KeyUp)];

    private static NativeMethods.Input[] PressKey(ushort key) => [Press(key, 0, 0), Press(key, 0, NativeMethods.KeyUp)];

    private static NativeMethods.Input Press(ushort key, ushort scan, uint flags) =>
        new() { Type = KeyboardType, Keyboard = new() { Key = key, Scan = scan, Flags = flags } };

    private bool IsInFront() => NativeMethods.GetForegroundWindow() == this.handle;
}
