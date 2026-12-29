using CommunityToolkit.Mvvm.ComponentModel;

namespace Hinkelstein.App.Foundation;

public abstract class Page : ObservableObject
{
    public abstract string Title { get; }

    // How long the vault stays open here without use; null means as long as the user has set.
    public virtual TimeSpan? Patience => null;

    // The user may leave the app for a moment, for example to send a code.
    public virtual bool IsWaiting => false;

    // Called when the page comes into view and whenever the vault changed underneath it.
    public virtual void Refresh()
    {
    }

    // Called every few seconds with news about which devices are online.
    public virtual void NotePresence()
    {
    }

    public virtual void Leave()
    {
    }
}
