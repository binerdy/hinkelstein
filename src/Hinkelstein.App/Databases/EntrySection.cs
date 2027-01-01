using Hinkelstein.App.Entries;

namespace Hinkelstein.App.Databases;

public sealed record EntrySection(string Name, EntryList Entries)
{
    public bool HasName => this.Name.Length > 0;
}
