using System.Security.Cryptography;
using System.Text.Json;
using Hinkelstein.Core.Foundation.Cryptography;
using Hinkelstein.Core.Foundation.Identity;
using Hinkelstein.Core.Foundation.Records;

namespace Hinkelstein.Core.Foundation.Storage;

internal sealed class RecordDatabase : IDisposable
{
    private readonly DeviceIdentity device;
    private readonly StampClock clock;
    private readonly IRights rights;
    private readonly Dictionary<string, int> replayed = [];
    private readonly Dictionary<string, int> counted = [];
    private readonly HashSet<(string Device, int Index)> gaps = [];
    private readonly Dictionary<RecordKey, List<(string Device, int Index)>> places = [];
    private bool isResting;

    public RecordDatabase(SealedDatabase files, KeyChain keys, DeviceIdentity device, StampClock clock, IRights rights)
    {
        this.Files = files;
        this.Keys = keys;
        this.device = device;
        this.clock = clock;
        this.rights = rights;
        this.Book = new RecordBook(rights);
        this.Refresh();
    }

    public SealedDatabase Files { get; }

    public KeyChain Keys { get; }

    public RecordBook Book { get; private set; }

    public bool CanWrite => this.rights.CountedChanges(this.Book, this.device.Id, this.device.Person) == int.MaxValue;

    public void Write(string record, string kind, params IEnumerable<(string Field, string? Value)> fields)
    {
        if (!this.CanWrite)
        {
            throw new InvalidOperationException("This database is no longer shared with you.");
        }

        var current = this.Book.Find(kind, record);
        var writes = fields
            .Where(field => current is null || current[field.Field] != field.Value || current.Fields.GetValueOrDefault(field.Field)?.HasConflict == true)
            .ToDictionary(
                field => field.Field,
                field => new FieldWrite(field.Value, [.. current?.Fields.GetValueOrDefault(field.Field)?.Heads.Select(head => head.Stamp) ?? []]));
        if (current is null || writes.Count > 0)
        {
            var replaced = writes.Values.SelectMany(write => write.Replaces).DefaultIfEmpty().Max();
            this.Append(new Change(this.clock.Next(replaced), record, kind, writes));
        }
    }

    public void Purge(params IEnumerable<RecordKey> records)
    {
        foreach (var record in records.ToList())
        {
            this.Append(Change.Purge(this.clock.Next(), record));
        }

        this.EraseBodiesOfPurgedRecords();
    }

    public void Refresh()
    {
        this.RequireKeys();
        var authors = this.Files.Lengths.Keys.ToLookup(author => this.rights.Decides(this.PersonOf(author)));
        this.ReplayAll(authors[true]);
        if (authors[false].Any(author => this.counted.TryGetValue(author, out var before) && before != this.CountedChangesOf(author)))
        {
            // Someone came or went, so what they wrote has to be judged again.
            this.StartOver();
            this.ReplayAll(authors[true]);
        }

        this.ReplayAll(authors[false]);
        this.EraseBodiesOfPurgedRecords();
    }

    // Without keys it can only be read, and only what the function leaves over.
    public void Rest(Func<string, string, string?, string?> shorten)
    {
        this.isResting = true;
        this.Keys.Dispose();
        this.Book.Withhold(shorten);
    }

    public void Dispose() => this.Keys.Dispose();

    private void RequireKeys()
    {
        if (this.isResting)
        {
            throw new InvalidOperationException("This needs the YubiKey.");
        }
    }

    private void Append(Change change)
    {
        this.RequireKeys();
        var log = this.Files.Log(this.device.Id);
        var plaintext = JsonSerializer.SerializeToUtf8Bytes(change, CoreJson.Default.Change);
        var sealedChange = SealedChange.Create(
            this.Keys.CurrentId,
            SealedBox.Seal(this.Keys.Current.Span, plaintext, this.ContextOf(this.device.Id, log.Length)));
        CryptographicOperations.ZeroMemory(plaintext);

        var head = LogHead.Sign(this.device.Key, this.device.Certificate, this.Files.Id, log.Length + 1, log.ChainAfter([sealedChange]));
        if (!this.Files.TryAppend(head, [sealedChange]))
        {
            throw new InvalidOperationException("The change does not fit the log of this device.");
        }

        this.Replay(this.device.Id);
    }

    private string PersonOf(string author) => this.Files.Log(author).Head?.Certificate.Person ?? string.Empty;

    private int CountedChangesOf(string author) => this.rights.CountedChanges(this.Book, author, this.PersonOf(author));

    private void StartOver()
    {
        this.Book = new RecordBook(this.rights);
        this.replayed.Clear();
        this.counted.Clear();
        this.gaps.Clear();
        this.places.Clear();
    }

    private void ReplayAll(IEnumerable<string> authors)
    {
        foreach (var author in authors)
        {
            this.counted[author] = this.CountedChangesOf(author);
            this.Replay(author);
        }
    }

    private void Replay(string author)
    {
        var log = this.Files.Log(author);
        foreach (var gap in this.gaps.Where(gap => gap.Device == author && log.Changes[gap.Index] is { Body: not null } filled && this.Keys.Has(filled.Key)).ToList())
        {
            this.gaps.Remove(gap);
            this.Take(log, author, gap.Index);
        }

        var end = Math.Min(log.Length, this.counted.GetValueOrDefault(author, int.MaxValue));
        for (var index = this.replayed.GetValueOrDefault(author); index < end; index++)
        {
            var sealedChange = log.Changes[index];
            if (sealedChange.Body is not null && !this.Keys.Has(sealedChange.Key))
            {
                // The key may still be on its way; stopping here keeps the order.
                return;
            }

            this.replayed[author] = index + 1;
            if (sealedChange.IsGap)
            {
                this.gaps.Add((author, index));
            }

            this.Take(log, author, index);
        }
    }

    private void Take(DeviceLog log, string author, int index)
    {
        if (this.TryRead(log.Changes[index], author, index) is { } change)
        {
            this.clock.Observe(change.Stamp);
            this.Remember(change, author, index);
            this.Book.Apply(change, log.Head!.Certificate.Person);
        }
    }

    private Change? TryRead(SealedChange sealedChange, string author, int index)
    {
        if (sealedChange.Body is not { } body)
        {
            return null;
        }

        try
        {
            using var plaintext = SealedBox.Open(this.Keys[sealedChange.Key].Span, body.Span, this.ContextOf(author, index));
            var change = JsonSerializer.Deserialize(plaintext.Span, CoreJson.Default.Change);
            return change?.IsWellFormed == true && change.Stamp.Device == author ? change : null;
        }
        catch (Exception exception) when (exception is CryptographicException or JsonException or FormatException or OverflowException)
        {
            // One member's broken change must not lock everyone out of the database.
            return null;
        }
    }

    private void Remember(Change change, string author, int index)
    {
        if (change.IsPurge)
        {
            return;
        }

        if (!this.places.TryGetValue(change.Target, out var known))
        {
            this.places[change.Target] = known = [];
        }

        known.Add((author, index));
    }

    private void EraseBodiesOfPurgedRecords()
    {
        var purged = this.places.Keys.Where(this.Book.IsPurged).ToList();
        this.Files.EraseBodies(purged.SelectMany(record => this.places[record]));
        foreach (var record in purged)
        {
            this.places.Remove(record);
        }

        foreach (var file in this.Book.TakeAbandonedFiles())
        {
            this.Files.DeleteFile(file);
        }
    }

    private string ContextOf(string author, int index) => $"change|{this.Files.Id}|{author}|{index}";
}
