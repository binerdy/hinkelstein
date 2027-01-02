namespace Hinkelstein.Core.Foundation.Records;

// Versions nobody has replaced yet are heads; several heads are a conflict. The order of arrival does not matter.
internal sealed class Field
{
    private readonly SortedDictionary<Stamp, FieldVersion> versions = [];
    private readonly HashSet<Stamp> replaced = [];
    private bool? hadConflict;

    public IReadOnlyCollection<FieldVersion> Versions => this.versions.Values;

    public IReadOnlyList<FieldVersion> Heads => [.. this.versions.Values.Where(version => !this.replaced.Contains(version.Stamp))];

    public FieldVersion? Current => this.versions.Values.LastOrDefault(version => !this.replaced.Contains(version.Stamp));

    public bool HasConflict => this.hadConflict ?? this.Heads.DistinctBy(head => head.Value).Skip(1).Any();

    public void Apply(Stamp stamp, FieldWrite write, string author)
    {
        this.versions[stamp] = new FieldVersion(stamp, write.Value, author);
        this.replaced.UnionWith(write.Replaces.Where(older => older < stamp));
    }

    public void Withhold(Func<string?, string?> shorten)
    {
        // Values that are gone cannot be compared any more.
        this.hadConflict = this.HasConflict;
        foreach (var (stamp, version) in this.versions.Where(version => !string.IsNullOrEmpty(version.Value.Value)).ToList())
        {
            var rest = shorten(version.Value);
            this.versions[stamp] = version with { Value = rest, IsWithheld = rest != version.Value };
        }
    }
}
