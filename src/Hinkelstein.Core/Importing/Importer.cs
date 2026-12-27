using System.Text;

namespace Hinkelstein.Core.Importing;

public static class Importer
{
    public static bool NeedsPassword(ReadOnlySpan<byte> file) => KeePassFile.IsKeePass(file);

    public static ImportResult Read(ReadOnlyMemory<byte> file, string password)
    {
        if (KeePassFile.IsKeePass(file.Span))
        {
            return KeePassImport.Read(KeePassFile.Open(file, password));
        }

        var text = Encoding.UTF8.GetString(file.Span).TrimStart('\uFEFF');
        return text.TrimStart().StartsWith('{') ? BitwardenImport.Read(text) : CsvImport.Read(text);
    }
}
