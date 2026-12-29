using System.Text;

namespace Hinkelstein.Core.Importing;

public static class Importer
{
    public static bool NeedsPassword(ReadOnlySpan<byte> file) => KeePassFile.IsKeePass(file);

    public static ImportResult Read(ReadOnlyMemory<byte> file, string password, CancellationToken cancellation)
    {
        try
        {
            return ReadKnown(file, password, cancellation);
        }
        catch (Exception exception) when (exception is not (ImportException or OperationCanceledException))
        {
            // Files come from anywhere, and a broken one may trip up the readers in any way.
            throw new ImportException("The file is damaged.", exception);
        }
    }

    private static ImportResult ReadKnown(ReadOnlyMemory<byte> file, string password, CancellationToken cancellation)
    {
        if (KeePassFile.IsKeePass(file.Span))
        {
            return KeePassImport.Read(KeePassFile.Open(file, password, cancellation));
        }

        var text = Encoding.UTF8.GetString(file.Span).TrimStart('\uFEFF');
        return text.TrimStart().StartsWith('{', StringComparison.Ordinal) ? BitwardenImport.Read(text) : CsvImport.Read(text);
    }
}
