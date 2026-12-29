using Hinkelstein.Desktop.Typing;

namespace Hinkelstein.Desktop.Windows;

internal sealed class WindowsTyping : ITypingSystem
{
    public IDisposable Listen(Action pressed) => new HotKey(pressed);

    public ITypingTarget? InFront() => TargetWindow.InFront();
}
