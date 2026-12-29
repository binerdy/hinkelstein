using Hinkelstein.App.Foundation;

namespace Hinkelstein.IPhone;

// Apple allows updates only through its store.
internal sealed class StoreUpdater : IUpdater
{
    public bool CanUpdate => false;

    public Task<string?> FindAsync(CancellationToken cancellation) => Task.FromResult<string?>(null);

    public Task<string?> PrepareAsync(CancellationToken cancellation) => Task.FromResult<string?>(null);

    public void InstallAndRestart()
    {
    }
}
