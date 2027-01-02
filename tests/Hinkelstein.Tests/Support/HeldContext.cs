using System.Collections.Concurrent;

namespace Hinkelstein.Tests.Support;

// A user interface that is busy until the test lets it go on.
internal sealed class HeldContext : SynchronizationContext, IDisposable
{
    private readonly BlockingCollection<Action> posted = [];

    public override void Post(SendOrPostCallback d, object? state) => this.posted.Add(() => d(state));

    public Task Start(Func<Task> deed)
    {
        var before = Current;
        SetSynchronizationContext(this);
        try
        {
            return deed();
        }
        finally
        {
            SetSynchronizationContext(before);
        }
    }

    public Action Next()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        return this.posted.Take(timeout.Token);
    }

    public void Dispose() => this.posted.Dispose();
}
