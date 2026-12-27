namespace Hinkelstein.Cli.Running;

// Written as name=database/title.
internal sealed record Handover(string Name, string Reference)
{
    public static Handover Parse(string text) =>
        text.Split('=', 2) is [{ Length: > 0 } name, { Length: > 0 } reference]
            ? new Handover(name, reference)
            : throw new UsageException($"Write '{text}' as name=database/title.");
}
