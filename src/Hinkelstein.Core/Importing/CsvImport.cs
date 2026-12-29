using System.Text;
using Hinkelstein.Core.Passwords;

namespace Hinkelstein.Core.Importing;

// Exports of Chrome, Edge, Firefox, Safari and Bitwarden; they differ only in the names of their columns.
internal static class CsvImport
{
    private static readonly string[] Titles = ["name", "title"];
    private static readonly string[] Websites = ["url", "login_uri"];
    private static readonly string[] UserNames = ["username", "login_username"];
    private static readonly string[] Passwords = ["password", "login_password"];
    private static readonly string[] Notes = ["note", "notes"];
    private static readonly string[] Groups = ["folder", "group", "grouping"];
    private static readonly string[] OneTimeCodes = ["otpauth", "login_totp", "totp"];

    public static ImportResult Read(string text)
    {
        var rows = ReadRows(text).ToList();
        if (rows.Count == 0 || !rows[0].Any(column => Passwords.Contains(column.Trim(), StringComparer.OrdinalIgnoreCase)))
        {
            throw new ImportException(ImportProblem.UnknownFormat);
        }

        var columns = rows[0].Select(column => column.Trim()).ToList();
        var entries = new List<ImportedEntry>();
        var skipped = new List<SkippedItem>();
        foreach (var row in rows.Skip(1).Where(row => row.Any(cell => cell.Length > 0)))
        {
            var draft = new EntryDraft
            {
                Title = Cell(Titles),
                Group = Cell(Groups),
                UserName = Cell(UserNames),
                Password = Cell(Passwords),
                Website = Cell(Websites),
                Notes = Cell(Notes),
            };
            draft = draft.Title.Length > 0 ? draft : draft with { Title = HostOf(draft.Website) };
            entries.Add(new ImportedEntry(draft, []));
            if (Cell(OneTimeCodes).Length > 0)
            {
                skipped.Add(new SkippedItem(draft.Title, SkipReason.OneTimeCode));
            }

            string Cell(string[] names)
            {
                var index = columns.FindIndex(column => names.Contains(column, StringComparer.OrdinalIgnoreCase));
                return index >= 0 && index < row.Count ? row[index] : string.Empty;
            }
        }

        return new ImportResult(entries, skipped);
    }

    private static string HostOf(string website) => Uri.TryCreate(website, UriKind.Absolute, out var uri) ? uri.Host : website;

    private static IEnumerable<List<string>> ReadRows(string text)
    {
        var row = new List<string>();
        var position = 0;
        while (position < text.Length)
        {
            var (cell, end) = text[position] == '"' ? ReadQuotedCell(text, position) : ReadPlainCell(text, position);
            row.Add(cell);
            var isEndOfRow = end >= text.Length || text[end] != ',';
            position = end + 1;
            if (isEndOfRow)
            {
                yield return row;
                row = [];
            }
        }
    }

    private static (string Cell, int End) ReadPlainCell(string text, int start)
    {
        var end = EndOfCell(text, start);
        return (text[start..end].TrimEnd('\r'), end);
    }

    // Inside quotes, a doubled quote stands for one.
    private static (string Cell, int End) ReadQuotedCell(string text, int start)
    {
        var cell = new StringBuilder();
        var position = start + 1;
        while (position < text.Length)
        {
            var quote = text.IndexOf('"', position, StringComparison.Ordinal);
            quote = quote < 0 ? text.Length : quote;
            cell.Append(text, position, quote - position);
            position = quote + 2;
            if (quote + 1 >= text.Length || text[quote + 1] != '"')
            {
                return (cell.ToString(), EndOfCell(text, Math.Min(quote + 1, text.Length)));
            }

            cell.Append('"');
        }

        return (cell.ToString(), text.Length);
    }

    private static int EndOfCell(string text, int start)
    {
        var end = text.AsSpan(start).IndexOfAny(',', '\n');
        return end < 0 ? text.Length : start + end;
    }
}
