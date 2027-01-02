using System.Globalization;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Hinkelstein.Core.Foundation.Cryptography;
using Hinkelstein.Core.Foundation.Records;
using Hinkelstein.Core.Foundation.Storage;
using Hinkelstein.Core.Sharing;
using Hinkelstein.Core.Vaults;

namespace Hinkelstein.Core.Passwords;

public sealed partial class Database : IDisposable
{
    public const int LargestAttachment = 100 * 1024 * 1024;

    internal const string InfoKind = "database";
    internal const string UseRecordKind = "use";
    internal const string AttachmentKind = "attachment";
    internal const string PersonKind = "person";

    private const string Yes = "yes";
    private const string No = "no";

    private readonly string me;

    internal Database(SealedDatabase files, KeyChain keys, string owner, OwnDevice own)
    {
        this.Owner = owner;
        this.me = own.Identity.Person;
        this.Records = new RecordDatabase(files, keys, own.Identity, own.Clock, new DatabaseRights(files.Id, owner, this.me, own.Clock));
        this.Members = new Members(this.Records);
    }

    public string Id => this.Records.Files.Id;

    public string Owner { get; }

    public bool IsMine => this.Owner == this.me;

    public string Name => this.Records.Book.Find(InfoKind, this.Id)?["name"] ?? string.Empty;

    // The rules for new passwords in this database.
    public PasswordRecipe Recipe
    {
        get
        {
            var info = this.Records.Book.Find(InfoKind, this.Id);
            var usual = new PasswordRecipe();
            return new PasswordRecipe
            {
                Length = int.TryParse(info?["passwordLength"], NumberStyles.None, CultureInfo.InvariantCulture, out var length) ? length : usual.Length,
                UseUpperCase = info?["passwordUpperCase"] != No,
                UseLowerCase = info?["passwordLowerCase"] != No,
                UseDigits = info?["passwordDigits"] != No,
                Symbols = info?["passwordSymbols"] ?? usual.Symbols,
            };
        }
    }

    public bool IsShared => this.Members.Current.Count > 0;

    public IReadOnlyList<Entry> Entries => [.. this.AllEntries().Where(entry => !entry.IsInRecycleBin)];

    public IReadOnlyList<Entry> RecycleBin => [.. this.AllEntries().Where(entry => entry.IsInRecycleBin)];

    public IReadOnlyList<string> Groups =>
        [.. this.Entries.Select(entry => entry.Group).Where(group => group.Length > 0).Distinct().Order(StringComparer.CurrentCultureIgnoreCase)];

    public DateTimeOffset? LastUsedAt => Latest(this.Records.Book.OfKind(UseRecordKind).Select(use => use.CreatedAt.Time));

    public DateTimeOffset? LastEditedAt => Latest(this.Records.Book.OfKind(Entry.RecordKind).Select(entry => entry.ChangedAt.Time));

    internal bool CanWrite => this.Records.CanWrite;

    internal Members Members { get; }

    internal RecordDatabase Records { get; }

    public void Rename(string name) => this.Records.Write(this.Id, InfoKind, ("name", name.Trim()));

    public void UseRecipe(PasswordRecipe recipe) => this.Records.Write(
        this.Id,
        InfoKind,
        ("passwordLength", recipe.Length.ToString(CultureInfo.InvariantCulture)),
        ("passwordUpperCase", recipe.UseUpperCase ? Yes : No),
        ("passwordLowerCase", recipe.UseLowerCase ? Yes : No),
        ("passwordDigits", recipe.UseDigits ? Yes : No),
        ("passwordSymbols", recipe.Symbols));

    public Entry? Find(string entry) => this.AllEntries().FirstOrDefault(candidate => candidate.Id == entry);

    public string Add(EntryDraft draft)
    {
        var id = NewId();
        this.Records.Write(id, Entry.RecordKind, Entry.FieldsOf(draft));
        return id;
    }

    public void Edit(string entry, EntryDraft draft) => this.Records.Write(entry, Entry.RecordKind, Entry.ChangesOf(draft, this.Records.Book.Find(Entry.RecordKind, entry)));

    public void ResolveConflict(string entry, string field, string? value) => this.Records.Write(entry, Entry.RecordKind, (field, value));

    public void ResolveConflict(string entry, string field, Stamp kept)
    {
        if (this.Find(entry)?.Conflicts.FirstOrDefault(conflict => conflict.Field == field)?.Versions.FirstOrDefault(version => version.Stamp == kept) is { } version)
        {
            this.ResolveConflict(entry, field, version.Value);
        }
    }

    public void MoveToRecycleBin(string entry) => this.Records.Write(entry, Entry.RecordKind, ("deleted", "yes"));

    public void Restore(string entry) => this.Records.Write(entry, Entry.RecordKind, ("deleted", null));

    public void EmptyRecycleBin(Confirmation confirmation)
    {
        confirmation.Use();
        var entries = this.RecycleBin.Select(entry => entry.Id).ToHashSet();
        var attachments = this.Records.Book.OfKind(AttachmentKind).Where(record => entries.Contains(record["entry"] ?? string.Empty)).Select(record => record.Id);
        var uses = this.Records.Book.OfKind(UseRecordKind).Where(use => entries.Contains(use["entry"] ?? string.Empty)).Select(use => use.Id);
        this.Records.Purge(
            [
                .. entries.Select(entry => new RecordKey(Entry.RecordKind, entry)),
                .. attachments.Select(attachment => new RecordKey(AttachmentKind, attachment)),
                .. uses.Select(use => new RecordKey(UseRecordKind, use)),
            ]);
    }

    public void NoteUse(string entry, UseKind kind)
    {
        if (this.CanWrite)
        {
            this.Records.Write(NewId(), UseRecordKind, ("entry", entry), ("use", kind.ToString()));
        }
    }

    public IReadOnlyList<EntryUse> UsesOf(string entry) =>
        [.. this.Records.Book.OfKind(UseRecordKind)
            .Where(use => use["entry"] == entry)
            .OrderByDescending(use => use.CreatedAt)
            .Select(use => new EntryUse(
                entry,
                Enum.TryParse<UseKind>(use["use"], out var kind) ? kind : UseKind.Revealed,
                use.CreatedAt.Time,
                use.Author,
                this.NameOf(use.Author)))];

    public IReadOnlyList<EntryEdit> HistoryOf(string entry) =>
        [.. (this.Records.Book.Find(Entry.RecordKind, entry)?.Fields ?? new Dictionary<string, Field>())
            .SelectMany(field => field.Value.Versions.Select(version => (Field: field.Key, Version: version)))
            .Where(edit => edit.Version.IsWithheld || edit.Version.Value is not (null or ""))
            .OrderByDescending(edit => edit.Version.Stamp)
            .Select(edit => new EntryEdit(
                edit.Field, edit.Version.Value, edit.Version.Stamp.Time, edit.Version.Author, this.NameOf(edit.Version.Author)))];

    public IReadOnlyList<Attachment> AttachmentsOf(string entry) =>
        [.. this.Records.Book.OfKind(AttachmentKind)
            .Where(record => record["entry"] == entry)
            .OrderBy(record => record.CreatedAt)
            .Select(record => new Attachment(
                record.Id,
                entry,
                record["name"] ?? string.Empty,
                long.TryParse(record["size"], NumberStyles.None, CultureInfo.InvariantCulture, out var size) ? size : 0,
                record.CreatedAt.Time))];

    public void Attach(string entry, string name, ReadOnlySpan<byte> content)
    {
        if (content.Length > LargestAttachment)
        {
            throw new ArgumentException("The file is too large.", nameof(content));
        }

        using var key = SecretBytes.Random(KeyDerivation.KeySize);
        var id = NewId();
        var box = SealedBox.Seal(key.Span, content, AttachmentContext(id));
        var file = Convert.ToHexString(SHA256.HashData(box));
        this.Records.Files.WriteFile(file, box);
        this.Records.Write(
            id,
            AttachmentKind,
            ("entry", entry),
            ("name", Path.GetFileName(name)),
            ("size", content.Length.ToString(CultureInfo.InvariantCulture)),
            ("file", file),
            ("key", Convert.ToBase64String(key.Span)));
    }

    // Null means the file has not been synced to this device yet.
    public SecretBytes? OpenAttachment(string attachment)
    {
        var record = this.Records.Book.Find(AttachmentKind, attachment);
        if (record?["file"] is not { } file || !SealedDatabase.IsSafeFileName(file) || !this.Records.Files.HasFile(file))
        {
            return null;
        }

        using var key = SecretBytes.TakeOver(Convert.FromBase64String(record["key"]!));
        return SealedBox.Open(key.Span, this.Records.Files.ReadFile(file), AttachmentContext(attachment));
    }

    public void DeleteAttachment(string attachment, Confirmation confirmation)
    {
        confirmation.Use();
        if (this.Records.Book.Find(AttachmentKind, attachment) is not null)
        {
            this.Records.Purge(new RecordKey(AttachmentKind, attachment));
        }
    }

    public string NameOf(string person)
    {
        var name = this.Records.Book.Find(PersonKind, person)?["name"];
        return string.IsNullOrEmpty(name) ? Fingerprint.Shorten(person) : name;
    }

    public void Dispose() => this.Records.Dispose();

    internal static string NewId() => Guid.NewGuid().ToString("N");

    // Ids come from other people too and become names of folders.
    internal static bool IsId(string? id) => id is not null && Id32().IsMatch(id);

    internal void Rest() => this.Records.Rest(WithoutSecrets);

    internal void IntroduceMe(string userName)
    {
        if (this.CanWrite)
        {
            this.Records.Write(this.me, PersonKind, ("name", userName));
        }
    }

    private static DateTimeOffset? Latest(IEnumerable<DateTimeOffset> times) => times.Max(time => (DateTimeOffset?)time);

    private static string AttachmentContext(string id) => $"attachment|{id}";

    // Everything not known to be harmless counts as a secret.
    private static string? WithoutSecrets(string kind, string field, string? value) => (kind, field) switch
    {
        (InfoKind or UseRecordKind or PersonKind or Members.RecordKind, _) => value,
        (AttachmentKind, "entry" or "name" or "size" or "file") => value,
        (Entry.RecordKind, "kind" or "title" or "group" or "userName" or "website" or "useOnly" or "deleted") => value,
        (Entry.RecordKind, "certificate") when KeyPair.ExpiryOf(value!) is not null && !HoldsPrivateKey(value!) => value,
        (Entry.RecordKind, "publicKey") when !HoldsPrivateKey(value!) => value,
        (Entry.RecordKind, "passkey") => Passkey.Read(value)?.WithoutSecrets().Print(),
        _ => null,
    };

    // People paste whole files, and some contain more than their name says.
    private static bool HoldsPrivateKey(string text) => text.Contains("PRIVATE KEY", StringComparison.Ordinal);

    [GeneratedRegex("^[0-9a-f]{32}$")]
    private static partial Regex Id32();

    private IEnumerable<Entry> AllEntries()
    {
        var lastUses = this.Records.Book.OfKind(UseRecordKind)
            .GroupBy(use => use["entry"] ?? string.Empty)
            .ToDictionary(uses => uses.Key, uses => uses.Max(use => use.CreatedAt).Time);
        return this.Records.Book.OfKind(Entry.RecordKind)
            .Select(record => Entry.From(record, lastUses.TryGetValue(record.Id, out var time) ? time : null))
            .OrderBy(entry => entry.Title, StringComparer.CurrentCultureIgnoreCase);
    }
}
