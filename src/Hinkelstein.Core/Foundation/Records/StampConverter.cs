using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Hinkelstein.Core.Foundation.Records;

internal sealed class StampConverter : JsonConverter<Stamp>
{
    public override Stamp Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var parts = (reader.GetString() ?? string.Empty).Split('@');
        var isStamp = parts.Length == 2
            && long.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var ticks)
            && ticks <= DateTimeOffset.MaxValue.Ticks;
        return isStamp
            ? new Stamp(long.Parse(parts[0], CultureInfo.InvariantCulture), parts[1])
            : throw new JsonException("This is not a stamp.");
    }

    public override void Write(Utf8JsonWriter writer, Stamp value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.ToString());
}
