namespace Hinkelstein.Cli;

// Everything after "--" belongs to the program that hink starts.
internal sealed class Arguments
{
    private readonly List<string> own;

    public Arguments(IEnumerable<string> args)
    {
        var all = args.ToList();
        var end = all.IndexOf("--");
        this.own = end < 0 ? all : all[..end];
        this.Command = end < 0 ? [] : all[(end + 1)..];
    }

    public IReadOnlyList<string> Command { get; }

    public string Text => string.Join(' ', this.own);

    public bool TakeFlag(string name) => this.own.Remove(name);

    public string? Take(string name) => this.TakeAll(name) is [.., var last] ? last : null;

    public IReadOnlyList<string> TakeAll(string name)
    {
        var values = new List<string>();
        int index;
        while ((index = this.own.IndexOf(name)) >= 0)
        {
            if (index + 1 >= this.own.Count)
            {
                throw new UsageException($"{name} needs a value.");
            }

            values.Add(this.own[index + 1]);
            this.own.RemoveRange(index, 2);
        }

        return values;
    }

    // Call last: whatever is left over by then is a mistake, unless it is a plain value.
    public IReadOnlyList<string> TakeRest()
    {
        var unknown = this.own.Find(argument => argument.StartsWith('-', StringComparison.Ordinal));
        return unknown is null ? [.. this.own] : throw new UsageException($"hink does not know '{unknown}' here.");
    }
}
