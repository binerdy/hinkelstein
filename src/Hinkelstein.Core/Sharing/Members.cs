using System.Text.Json;
using Hinkelstein.Core.Foundation.Identity;
using Hinkelstein.Core.Foundation.Storage;

namespace Hinkelstein.Core.Sharing;

// The devices of other people that may have a shared database. Only the owner's word counts.
internal sealed class Members(RecordDatabase records)
{
    public const string RecordKind = "member";

    public IReadOnlyList<Member> Current =>
        [.. records.Book.OfKind(RecordKind)
            .Where(record => record["removed"] is null)
            .Select(record => new Member(
                JsonSerializer.Deserialize(record["certificate"]!, CoreJson.Default.Certificate)!, record["deviceName"] ?? string.Empty))];

    public DateTimeOffset? LastDismissal =>
        records.Book.OfKind(RecordKind)
            .SelectMany(record => record.Fields["removed"].Versions)
            .Where(version => version.Value is not null)
            .Max(version => (DateTimeOffset?)version.Stamp.Time);

    public void Admit(Certificate certificate, string deviceName) =>
        records.Write(
            RecordId(certificate.Device),
            RecordKind,
            ("certificate", JsonSerializer.Serialize(certificate, CoreJson.Default.Certificate)),
            ("deviceName", deviceName),
            ("removed", null));

    public void Dismiss(string device) => records.Write(RecordId(device), RecordKind, ("removed", "yes"));

    private static string RecordId(string device) => $"member/{device}";
}
