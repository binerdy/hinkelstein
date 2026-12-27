namespace Hinkelstein.Core.Foundation.Storage;

internal sealed class DeviceLog
{
    private readonly List<SealedChange> changes = [];

    public LogHead? Head { get; private set; }

    public IReadOnlyList<SealedChange> Changes => this.changes;

    public int Length => this.changes.Count;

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

    public void RemoveBody(int index) => this.changes[index] = this.changes[index].WithoutBody();
}
