using Hinkelstein.Desktop.Linux.Typing;
using Hinkelstein.Desktop.Typing;
using Hinkelstein.Tests.Support;

namespace Hinkelstein.Tests;

// Needs a screen of X11; CI brings one along.
[Collection("X11 keyboard")]
public sealed class LinuxTypingTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_login_arrives_letter_by_letter_even_what_the_keyboard_does_not_have(bool hasCapsLock)
    {
        var display = Open();
        await using var manager = new X11Manager();
        await using var window = new X11Window("Bank");
        var target = await InFrontAsync("Bank");
        await using var hinkelstein = new X11Window("Hinkelstein");
        await InFrontAsync("Hinkelstein");
        _ = X11.LockModifiers(display, X11.CoreKeyboard, X11.CapsLock, hasCapsLock ? X11.CapsLock : 0);

        try
        {
            Assert.True(await target.TypeAsync("obelix@Gaul.example", "Men-hir_42{~}\\ Grüße €漢😀 aaAA"));

            Assert.Empty(await hinkelstein.CloseAsync());
            Assert.Equal("obelix@Gaul.example\tMen-hir_42{~}\\ Grüße €漢😀 aaAA", await window.CloseAsync());
            _ = X11.GetKeyboardState(display, X11.CoreKeyboard, out var state);
            Assert.Equal(hasCapsLock, (state.Locked & X11.CapsLock) != 0);
            Assert.Equal(0, X11.KeyOf(display, 0x0100_6F22));
        }
        finally
        {
            _ = X11.LockModifiers(display, X11.CoreKeyboard, X11.CapsLock, 0);
            _ = X11.CloseDisplay(display);
        }
    }

    [Fact]
    public async Task Typing_stops_when_another_window_comes_to_the_front()
    {
        _ = X11.CloseDisplay(Open());
        await using var manager = new X11Manager();
        await using var bank = new X11Window("Bank");
        var target = await InFrontAsync("Bank");
        var password = new string('x', 400);

        var typing = target.TypeAsync("obelix", password);
        while (bank.Length < 20 && !typing.IsCompleted)
        {
            await Task.Delay(10);
        }

        await using var chat = new X11Window("Chat");

        Assert.False(await typing);
        Assert.InRange(bank.Length, 20, password.Length);
        Assert.InRange(chat.Length, 0, 1);
    }

    [Fact]
    public async Task The_shortcut_works_wherever_the_user_is()
    {
        var display = Open();
        using var pressed = new SemaphoreSlim(0);
        using var shortcut = new X11Shortcut(() => pressed.Release());
        using var keys = FakeKeys.TryOpen()!;
        await Task.Delay(500);

        const nuint Control = 0xFFE3;
        const nuint Alt = 0xFFE9;
        keys.Press([X11.KeyOf(display, 'h')]);
        Assert.False(await pressed.WaitAsync(300));
        keys.Press([X11.KeyOf(display, Control), X11.KeyOf(display, Alt), X11.KeyOf(display, 'h')]);

        Assert.True(await pressed.WaitAsync(3000));
        _ = X11.CloseDisplay(display);
    }

    [Theory]
    [InlineData("Google-chrome", true)]
    [InlineData("org.mozilla.firefox", true)]
    [InlineData("Microsoft-edge", true)]
    [InlineData("msedge", true)]
    [InlineData("KeePass", false)]
    [InlineData("Archiver", false)]
    public void Browsers_are_recognised_by_their_name(string program, bool expected) => Assert.Equal(expected, Browsers.Include(program));

    private static nint Open()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "This is the keyboard of Linux.");
        var display = X11.OpenDisplay(null);
        Assert.SkipWhen(display == 0, "There is no screen of X11.");
        return display;
    }

    private static async Task<X11Target> InFrontAsync(string title)
    {
        var display = X11.OpenDisplay(null);
        for (var attempt = 0; attempt < 100; attempt++)
        {
            if (X11Target.InFront(display) is { } target && target.Title == title)
            {
                return target;
            }

            await Task.Delay(50);
        }

        throw new InvalidOperationException($"The window {title} never came to the front.");
    }
}
