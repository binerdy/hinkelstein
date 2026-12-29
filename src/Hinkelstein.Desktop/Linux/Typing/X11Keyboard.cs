using System.Runtime.InteropServices;
using System.Text;

namespace Hinkelstein.Desktop.Linux.Typing;

// Presses keys as the current keyboard layout has them. What the layout lacks is put on unused keys for a moment.
internal sealed class X11Keyboard : IDisposable
{
    private const nuint TabSymbol = 0xFF09;
    private const nuint ShiftSymbol = 0xFFE1;
    private const nuint UnicodeSymbols = 0x0100_0000;
    private static readonly TimeSpan Pause = TimeSpan.FromMilliseconds(5);

    private readonly nint display;
    private readonly FakeKeys fakeKeys;
    private readonly byte shiftKey;
    private readonly bool hadCapsLock;
    private readonly Dictionary<nuint, (byte Key, bool NeedsShift)> strokes = [];
    private readonly List<byte> borrowed = [];

    private X11Keyboard(nint display, FakeKeys fakeKeys)
    {
        this.display = display;
        this.fakeKeys = fakeKeys;
        this.shiftKey = X11.KeyOf(display, ShiftSymbol);
        this.hadCapsLock = (this.State().Locked & X11.CapsLock) != 0;
        if (this.hadCapsLock)
        {
            _ = X11.LockModifiers(display, X11.CoreKeyboard, X11.CapsLock, 0);
        }
    }

    // Null if the text needs more keys than there are.
    public static X11Keyboard? TryPrepare(nint display, string text)
    {
        if (FakeKeys.TryOpen() is not { } fakeKeys)
        {
            return null;
        }

        var keyboard = new X11Keyboard(display, fakeKeys);
        if (keyboard.TryFind([TabSymbol, .. SymbolsOf(text)]))
        {
            return keyboard;
        }

        keyboard.Dispose();
        return null;
    }

    // A key that the user still holds down would change what is typed.
    public bool IsFree() => this.State().Pressed == 0;

    public async Task<bool> TypeAsync(string text, Func<bool> mayGoOn)
    {
        foreach (var (key, needsShift) in SymbolsOf(text).Select(symbol => this.strokes[symbol]))
        {
            if (!mayGoOn())
            {
                return false;
            }

            byte[] keys = needsShift ? [this.shiftKey, key] : [key];
            this.fakeKeys.Press(keys);
            await Task.Delay(Pause);
        }

        return true;
    }

    public void Dispose()
    {
        foreach (var key in this.borrowed)
        {
            _ = X11.ChangeMapping(this.display, key, 1, [0], 1);
        }

        if (this.hadCapsLock)
        {
            _ = X11.LockModifiers(this.display, X11.CoreKeyboard, X11.CapsLock, X11.CapsLock);
        }

        _ = X11.Synchronize(this.display, 0);
        this.fakeKeys.Dispose();
    }

    private static IEnumerable<nuint> SymbolsOf(string text) => text.EnumerateRunes().Select(SymbolOf);

    private static nuint SymbolOf(Rune character) => character.Value switch
    {
        '\t' => TabSymbol,
        (>= 0x20 and < 0x7F) or (>= 0xA0 and <= 0xFF) => (nuint)character.Value,
        _ => UnicodeSymbols | (nuint)character.Value,
    };

    private bool TryFind(IEnumerable<nuint> symbols)
    {
        _ = X11.GetKeyRange(this.display, out var first, out var last);
        byte[] keys = [.. Enumerable.Range(first, last - first + 1).Select(key => (byte)key)];
        var unused = new Queue<byte>(this.FindUnused(keys));
        var group = this.State().Group;
        foreach (var symbol in symbols.Distinct())
        {
            if (keys.FirstOrDefault(key => X11.SymbolOf(this.display, key, group, 0) == symbol) is var plain and not 0)
            {
                this.strokes[symbol] = (plain, false);
            }
            else if (keys.FirstOrDefault(key => X11.SymbolOf(this.display, key, group, 1) == symbol) is var shifted and not 0)
            {
                this.strokes[symbol] = (shifted, true);
            }
            else if (unused.TryDequeue(out var spare))
            {
                _ = X11.ChangeMapping(this.display, spare, 2, [symbol, symbol], 1);
                this.borrowed.Add(spare);
                this.strokes[symbol] = (spare, false);
            }
            else
            {
                return false;
            }
        }

        _ = X11.Synchronize(this.display, 0);
        return true;
    }

    private IEnumerable<byte> FindUnused(byte[] keys)
    {
        var mapping = X11.GetMapping(this.display, keys[0], keys.Length, out var symbolsPerKey);
        var symbols = new nint[keys.Length * symbolsPerKey];
        Marshal.Copy(mapping, symbols, 0, symbols.Length);
        _ = X11.Free(mapping);
        return keys.Where((_, position) => symbols.AsSpan(position * symbolsPerKey, symbolsPerKey).IndexOfAnyExcept(0) < 0);
    }

    private X11.KeyboardState State()
    {
        _ = X11.GetKeyboardState(this.display, X11.CoreKeyboard, out var state);
        return state;
    }
}
