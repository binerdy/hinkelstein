using Hinkelstein.App.Foundation;
using Hinkelstein.Core.Passwords;

namespace Hinkelstein.App.Entries;

public sealed record KindOption(EntryKind Kind)
{
    public static IReadOnlyList<KindOption> All { get; } = [.. Enum.GetValues<EntryKind>().Select(kind => new KindOption(kind))];

    public string Name => Texts.Get($"kind.{this.Kind}");
}
