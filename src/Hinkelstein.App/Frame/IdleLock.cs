using Avalonia.Threading;

namespace Hinkelstein.App.Frame;

internal sealed class IdleLock : IDisposable
{
    private readonly DispatcherTimer timer;
    private long lastActivity = Environment.TickCount64;

    public IdleLock(Func<TimeSpan> patience, Action expired)
    {
        this.timer = new DispatcherTimer(TimeSpan.FromSeconds(2), DispatcherPriority.Background, (_, _) =>
        {
            if (Environment.TickCount64 - this.lastActivity > patience().TotalMilliseconds)
            {
                expired();
            }
        });
        this.timer.Start();
    }

    public void NoteActivity() => this.lastActivity = Environment.TickCount64;

    public void Dispose() => this.timer.Stop();
}
