using System.Globalization;
using System.Text.Json.Serialization;

namespace Hinkelstein.Core.Foundation.Records;

[JsonConverter(typeof(StampConverter))]
public readonly record struct Stamp(long Ticks, string Device) : IComparable<Stamp>
{
    public DateTimeOffset Time => new(this.Ticks, TimeSpan.Zero);

    internal bool IsReal => this.Ticks >= 0 && this.Ticks < DateTimeOffset.MaxValue.Ticks;

    public static bool operator <(Stamp left, Stamp right) => left.CompareTo(right) < 0;

    public static bool operator >(Stamp left, Stamp right) => left.CompareTo(right) > 0;

    public static bool operator <=(Stamp left, Stamp right) => left.CompareTo(right) <= 0;

    public static bool operator >=(Stamp left, Stamp right) => left.CompareTo(right) >= 0;

    public int CompareTo(Stamp other)
    {
        var byTime = this.Ticks.CompareTo(other.Ticks);
        return byTime != 0 ? byTime : string.CompareOrdinal(this.Device, other.Device);
    }

    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{this.Ticks}@{this.Device}");
}
