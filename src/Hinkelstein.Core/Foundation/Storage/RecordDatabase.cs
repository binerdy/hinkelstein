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
    private readonly Dictionary<string, int> replayed = [];
    private readonly Dictionary<string, List<(string Device, int Index)>> places = [];

    public RecordDatabase(SealedDatabase files, KeyChain keys, DeviceIdentity device, StampClock clock, Func<Change, string, bool> isAllowed)
    {
        this.Files = files;
        this.Keys = keys;
        this.device = device;
        this.clock = clock;
        this.Book = new RecordBook(isAllowed);
        this.Refresh();
    }

    public SealedDatabase Files { get; }

    public KeyChain Keys { get; }

    public RecordBook Book { get; }

    public void Write(string record, string kind, params IEnumerable<(string Field, string? Value)> fields)
    {
        var current = this.Book.Find(record);
        var writes = fields
            .Where(field => current is null || current[field.Field] != field.Value || current.Fields[field.Field].HasConflict)
            .ToDictionary(
                field => field.Field,
                field => new FieldWrite(field.Value, [.. current?.Fields.GetValueOrDefault(field.Field)?.Heads.Select(head => head.Stamp) ?? []]));
        if (current is null || writes.Count > 0)
        {
            this.Append(new Change(this.clock.Next(), record, kind, writes));
        }
    }

    public void Purge(IEnumerable<string> records)
    {
        foreach (var record in records.ToList())
        {
            this.Append(Change.Purge(this.clock.Next(), record));
        }

        this.EraseBodiesOfPurgedRecords();
    }

    public void Refresh()
    {
        foreach (var author in this.Files.Lengths.Keys)
        {
            this.Replay(author);
        }

        this.EraseBodiesOfPurgedRecords();
    }

    public void Dispose() => this.Keys.Dispose();

    private void Append(Change change)
    {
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

    private void Replay(string author)
    {
        var log = this.Files.Log(author);
        var person = log.Head?.Certificate.Person ?? string.Empty;
        for (var index = this.replayed.GetValueOrDefault(author); index < log.Length; index++)
        {
            var sealedChange = log.Changes[index];
            if (sealedChange.Body is not null && !this.Keys.Has(sealedChange.Key))
            {
                // The key may still be on its way; stopping here keeps the order.
                return;
            }

            this.replayed[author] = index + 1;
            if (this.TryRead(sealedChange, author, index) is { } change)
            {
                this.clock.Observe(change.Stamp);
                this.Remember(change.Record, author, index, change.Kind);
                this.Book.Apply(change, person);
            }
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
            return change?.Stamp.Device == author ? change : null;
        }
        catch (Exception exception) when (exception is CryptographicException or JsonException)
        {
            // One member's broken change must not lock everyone out of the database.
            return null;
        }
    }

    private void Remember(string record, string author, int index, string kind)
    {
        if (kind == Change.PurgeKind)
        {
            return;
        }

        if (!this.places.TryGetValue(record, out var known))
        {
            this.places[record] = known = [];
        }

        known.Add((author, index));
    }

    private void EraseBodiesOfPurgedRecords()
    {
        var purged = this.places.Keys.Where(this.Book.IsPurged).ToList();
        this.Files.RemoveBodies(purged.SelectMany(record => this.places[record]));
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
