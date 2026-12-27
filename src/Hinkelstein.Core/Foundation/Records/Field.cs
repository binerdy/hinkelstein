namespace Hinkelstein.Core.Foundation.Records;

// Versions nobody has replaced yet are heads; several heads are a conflict. The order of arrival does not matter.
internal sealed class Field
{
    private readonly SortedDictionary<Stamp, FieldVersion> versions = [];
    private readonly HashSet<Stamp> replaced = [];

    public IReadOnlyCollection<FieldVersion> Versions => this.versions.Values;

    public IReadOnlyList<FieldVersion> Heads => [.. this.versions.Values.Where(version => !this.replaced.Contains(version.Stamp))];

    public FieldVersion? Current => this.versions.Values.LastOrDefault(version => !this.replaced.Contains(version.Stamp));

    public bool HasConflict => this.Heads.DistinctBy(head => head.Value).Skip(1).Any();

    public void Apply(Stamp stamp, FieldWrite write, string author)
    {
        this.versions[stamp] = new FieldVersion(stamp, write.Value, author);
        this.replaced.UnionWith(write.Replaces.Where(older => older < stamp));
    }
}
