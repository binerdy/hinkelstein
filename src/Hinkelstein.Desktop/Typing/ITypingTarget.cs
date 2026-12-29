namespace Hinkelstein.Desktop.Typing;

// The window that was in front when the user pressed the shortcut.
internal interface ITypingTarget
{
    string Title { get; }

    bool IsBrowser { get; }

    bool IsOurs { get; }

    // Never presses Enter, so the user sees where the text went before anything is sent. False if another window got in the way.
    Task<bool> TypeAsync(string userName, string password);
}
