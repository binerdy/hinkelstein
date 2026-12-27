using System.Globalization;
using System.Text.Json;
using Hinkelstein.Core.Foundation.Identity;
using Hinkelstein.Core.Foundation.Records;
using Hinkelstein.Core.Foundation.Storage;

namespace Hinkelstein.Core.Sharing;

// The devices of other people that may have a shared database. Only the owner's word counts.
internal sealed class Members(RecordDatabase records)
{
    public const string RecordKind = "member";

    public IReadOnlyList<Member> Current => In(records.Book);

    public DateTimeOffset? LastDismissal =>
        records.Book.OfKind(RecordKind)
            .SelectMany(record => record.Fields.GetValueOrDefault("removed")?.Versions ?? [])
            .Where(version => version.Value is not null)
            .Max(version => (DateTimeOffset?)version.Stamp.Time);

    public static IReadOnlyList<Member> In(RecordBook book) =>
        [.. book.OfKind(RecordKind).Where(record => record["removed"] is null).Select(ToMember).OfType<Member>()];

    public static int WrittenBeforeDismissal(RecordBook book, string device) =>
        book.OfKind(RecordKind)
            .Where(record => record["removed"] is not null)
            .SelectMany(record => (record["written"] ?? string.Empty).Split(','))
            .Select(written => written.Split(':'))
            .Where(parts => parts.Length == 2 && parts[0] == device)
            .Select(parts => int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var count) ? count : 0)
            .DefaultIfEmpty()
            .Max();

    public void Admit(Certificate certificate, string deviceName) =>
        records.Write(
            certificate.Device,
            RecordKind,
            ("certificate", JsonSerializer.Serialize(certificate, CoreJson.Default.Certificate)),
            ("deviceName", deviceName),
            ("removed", null));

    // The friend may also have written on devices we never met, so the list covers all of them.
    public void Dismiss(Member member)
    {
        var written = records.Files.LengthsBy(member.Person)
            .Select(log => string.Create(CultureInfo.InvariantCulture, $"{log.Key}:{log.Value}"));
        records.Write(member.Device, RecordKind, ("removed", "yes"), ("written", string.Join(',', written)));
    }

    private static Member? ToMember(Record record)
    {
        try
        {
            var certificate = JsonSerializer.Deserialize(record["certificate"] ?? "null", CoreJson.Default.Certificate);
            return certificate?.IsValid == true ? new Member(certificate, record["deviceName"] ?? string.Empty) : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
