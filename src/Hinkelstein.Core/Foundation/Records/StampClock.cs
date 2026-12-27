namespace Hinkelstein.Core.Foundation.Records;

internal sealed class StampClock(TimeProvider time, string device)
{
    // A device with a badly wrong clock must not drag everyone else into the future.
    private static readonly TimeSpan ToleratedDrift = TimeSpan.FromDays(1);

    private readonly Lock gate = new();
    private long latest;

    public Stamp Next()
    {
        lock (this.gate)
        {
            this.latest = Math.Max(this.latest + 1, time.GetUtcNow().Ticks);
            return new Stamp(this.latest, device);
        }
    }

    public void Observe(Stamp stamp)
    {
        lock (this.gate)
        {
            if (stamp.Ticks <= (time.GetUtcNow() + ToleratedDrift).Ticks)
            {
                this.latest = Math.Max(this.latest, stamp.Ticks);
            }
        }
    }
}
