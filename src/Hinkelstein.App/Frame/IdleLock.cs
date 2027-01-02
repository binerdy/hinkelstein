using Avalonia.Threading;

namespace Hinkelstein.App.Frame;

internal sealed class IdleLock : IDisposable
{
    private readonly Func<TimeSpan> patience;
    private readonly Action expired;
    private readonly DispatcherTimer timer;
    private long lastActivity = Environment.TickCount64;

    public IdleLock(Func<TimeSpan> patience, Action expired)
    {
        this.patience = patience;
        this.expired = expired;
        this.timer = new DispatcherTimer(TimeSpan.FromSeconds(2), DispatcherPriority.Background, (_, _) => this.Check());
        this.timer.Start();
    }

    public void NoteActivity() => this.lastActivity = Environment.TickCount64;

    public void Check()
    {
        if (Environment.TickCount64 - this.lastActivity > this.patience().TotalMilliseconds)
        {
            this.expired();
        }
    }

    public void Dispose() => this.timer.Stop();
}
