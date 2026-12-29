namespace Hinkelstein.Desktop.Typing;

internal interface ITypingSystem
{
    // Calls back whenever the user presses Ctrl+Alt+H, wherever that is.
    IDisposable Listen(Action pressed);

    ITypingTarget? InFront();
}
