using Hinkelstein.Core.Foundation.Records;

namespace Hinkelstein.Core.Passwords;

public sealed record Entry : EntryDraft
{
    internal const string RecordKind = "entry";

    public required string Id { get; init; }

    public required DateTimeOffset CreatedAt { get; init; }

    public required DateTimeOffset EditedAt { get; init; }

    public DateTimeOffset? LastUsedAt { get; init; }

    public bool IsInRecycleBin { get; init; }

    public required IReadOnlyList<EntryConflict> Conflicts { get; init; }

    // Fields that have a value, which only the YubiKey brings back.
    public required IReadOnlySet<string> Withheld { get; init; }

    public bool HasPassword => this.Password.Length > 0 || this.Withheld.Contains("password");

    public bool HasPrivateKey => this.PrivateKey.Length > 0 || this.Withheld.Contains("privateKey");

    internal static Entry From(Record record, DateTimeOffset? lastUsedAt) =>
        new()
        {
            Id = record.Id,
            CreatedAt = record.CreatedAt.Time,
            EditedAt = record.ChangedAt.Time,
            LastUsedAt = lastUsedAt,
            IsInRecycleBin = record["deleted"] is not null,
            Conflicts = [.. record.Fields
                .Where(field => field.Value.HasConflict)
                .Select(field => new EntryConflict(field.Key, field.Value.Heads))],
            Withheld = record.Fields.Where(field => field.Value.Current?.IsWithheld == true).Select(field => field.Key).ToHashSet(),
            Kind = Enum.TryParse<EntryKind>(record["kind"], out var kind) ? kind : EntryKind.Login,
            Title = record["title"] ?? string.Empty,
            Group = record["group"] ?? string.Empty,
            UserName = record["userName"] ?? string.Empty,
            Password = record["password"] ?? string.Empty,
            Website = record["website"] ?? string.Empty,
            Notes = record["notes"] ?? string.Empty,
            Certificate = record["certificate"] ?? string.Empty,
            PublicKey = record["publicKey"] ?? string.Empty,
            PrivateKey = record["privateKey"] ?? string.Empty,
            Passkey = Passkey.Read(record["passkey"]),
            UseOnly = record["useOnly"] is not null,
        };

    // A passkey from a newer version may not be readable here, and saving the entry must not damage it.
    internal static IEnumerable<(string Field, string? Value)> ChangesOf(EntryDraft draft, Record? before)
    {
        var hasNewPasskey = Passkey.Read(before?["passkey"]) != draft.Passkey;
        return FieldsOf(draft).Where(change => change.Field != "passkey" || hasNewPasskey);
    }

    internal static IEnumerable<(string Field, string? Value)> FieldsOf(EntryDraft draft) =>
    [
        ("kind", draft.Kind.ToString()),
        ("title", draft.Title.Trim()),
        ("group", draft.Group.Trim()),
        ("userName", draft.UserName),
        ("password", draft.Password),
        ("website", draft.Website.Trim()),
        ("notes", draft.Notes),
        ("certificate", draft.Certificate),
        ("publicKey", draft.PublicKey),
        ("privateKey", draft.PrivateKey),
        ("passkey", draft.Passkey?.Print()),
        ("useOnly", draft.UseOnly ? "yes" : null),
    ];
}
