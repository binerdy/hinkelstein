using CommunityToolkit.Mvvm.ComponentModel;

namespace Hinkelstein.App.Foundation;

public abstract class Page : ObservableObject
{
    public abstract string Title { get; }

    // Called when the page comes into view and whenever the vault changed underneath it.
    public virtual void Refresh()
    {
    }

    public virtual void Leave()
    {
    }
}
