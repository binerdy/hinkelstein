namespace Hinkelstein.Core.Foundation.Records;

internal sealed class StampClock(TimeProvider time, string device)
{
    // A device with a badly wrong clock must not drag everyone else into the future.
    private static readonly TimeSpan ToleratedDrift = TimeSpan.FromDays(1);

    private readonly Lock gate = new();
    private long latest;

    // Later than what it replaces, even if that was written by a device whose clock runs ahead.
    public Stamp Next(Stamp? replaced = null)
    {
        lock (this.gate)
        {
            this.latest = Math.Max(this.latest + 1, time.GetUtcNow().Ticks);
            return new Stamp(Math.Max(this.latest, (replaced?.Ticks ?? 0) + 1), device);
        }
    }

    public bool IsPlausible(Stamp stamp) => stamp.Ticks <= (time.GetUtcNow() + ToleratedDrift).Ticks;

    public void Observe(Stamp stamp)
    {
        lock (this.gate)
        {
            if (this.IsPlausible(stamp))
            {
                this.latest = Math.Max(this.latest, stamp.Ticks);
            }
        }
    }
}
