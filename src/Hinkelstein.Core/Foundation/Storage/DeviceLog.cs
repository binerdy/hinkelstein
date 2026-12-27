namespace Hinkelstein.Core.Foundation.Storage;

internal sealed class DeviceLog
{
    private readonly List<SealedChange> changes = [];

    public LogHead? Head { get; private set; }

    public IReadOnlyList<SealedChange> Changes => this.changes;

    public int Length => this.changes.Count;

    public IReadOnlyList<int> Gaps => [.. Enumerable.Range(0, this.Length).Where(index => this.changes[index].IsGap)];

    public byte[] ChainAfter(IEnumerable<SealedChange> added) =>
        added.Aggregate((this.Head?.Chain ?? LogHead.StartOfChain).ToArray(), (chain, change) => LogHead.Extend(chain, change));

    public bool Fits(LogHead head, IReadOnlyList<SealedChange> added) =>
        head.Length == this.Length + added.Count
        && added.All(change => change.IsIntact)
        && this.ChainAfter(added).AsSpan().SequenceEqual(head.Chain.Span);

    public void Append(LogHead head, IEnumerable<SealedChange> added)
    {
        this.changes.AddRange(added);
        this.Head = head;
    }

    public void Erase(int index) => this.changes[index] = this.changes[index].Erase();

    public bool TryFill(int index, ReadOnlyMemory<byte> body)
    {
        var isMissing = index >= 0 && index < this.Length && this.changes[index].IsGap && this.changes[index].Matches(body);
        if (isMissing)
        {
            this.changes[index] = this.changes[index] with { Body = body };
        }

        return isMissing;
    }
}
