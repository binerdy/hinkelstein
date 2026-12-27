namespace Hinkelstein.App.Foundation;

public interface IUpdater
{
    bool CanUpdate { get; }

    // Returns the version that is ready to be installed, or null if there is nothing newer.
    Task<string?> PrepareAsync(CancellationToken cancellation);

    void InstallAndRestart();
}
