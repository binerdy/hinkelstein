using Hinkelstein.Core.Updates;

namespace Hinkelstein.App.Foundation;

public static class ReleaseSource
{
    public static Uri Address { get; } = new("https://github.com/binerdy/hinkelstein/releases/latest/download/", UriKind.Absolute);

    // Empty until the developer has created signing keys; without them the app never updates itself.
    public static IReadOnlyList<ReleaseSigner> Signers { get; } = ReadSigners();

    private static IReadOnlyList<ReleaseSigner> ReadSigners()
    {
        using var file = typeof(ReleaseSource).Assembly.GetManifestResourceStream("release-signers.txt")!;
        using var reader = new StreamReader(file);
        return ReleaseSigner.ReadAll(reader.ReadToEnd());
    }
}
