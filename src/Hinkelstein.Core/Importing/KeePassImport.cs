using System.Xml.Linq;
using Hinkelstein.Core.Passwords;

namespace Hinkelstein.Core.Importing;

internal static class KeePassImport
{
    private const int DeepestGroup = 100;

    private static readonly string[] KnownFields = ["Title", "UserName", "Password", "URL", "Notes"];

    public static ImportResult Read(KeePassContent content)
    {
        var entries = new List<ImportedEntry>();
        var skipped = new List<SkippedItem>();
        var recycleBin = content.Document.Descendants("RecycleBinUUID").FirstOrDefault()?.Value;
        var root = content.Document.Root!.Element("Root")!.Element("Group")!;
        ReadGroup(root, string.Empty, depth: 0);
        return new ImportResult(entries, skipped);

        void ReadGroup(XElement group, string path, int depth)
        {
            if (depth > DeepestGroup)
            {
                throw new InvalidDataException("The groups are nested too deeply.");
            }

            if (group.Element("UUID")?.Value == recycleBin)
            {
                return;
            }

            foreach (var entry in group.Elements("Entry"))
            {
                var fields = entry.Elements("String").ToDictionary(field => field.Element("Key")!.Value, field => field.Element("Value")?.Value ?? string.Empty);
                entries.Add(new ImportedEntry(ToDraft(fields, path), FilesOf(entry, content.Files)));
                if (fields.Keys.Any(IsOneTimeCode))
                {
                    skipped.Add(new SkippedItem(fields.GetValueOrDefault("Title", string.Empty), SkipReason.OneTimeCode));
                }
            }

            foreach (var child in group.Elements("Group"))
            {
                var name = child.Element("Name")?.Value ?? string.Empty;
                ReadGroup(child, path.Length > 0 ? $"{path} / {name}" : name, depth + 1);
            }
        }
    }

    private static EntryDraft ToDraft(Dictionary<string, string> fields, string group)
    {
        var more = fields
            .Where(field => !KnownFields.Contains(field.Key) && !IsOneTimeCode(field.Key) && field.Value.Length > 0)
            .Select(field => $"{field.Key}: {field.Value}");
        return new EntryDraft
        {
            Title = fields.GetValueOrDefault("Title", string.Empty),
            Group = group,
            UserName = fields.GetValueOrDefault("UserName", string.Empty),
            Password = fields.GetValueOrDefault("Password", string.Empty),
            Website = fields.GetValueOrDefault("URL", string.Empty),
            Notes = string.Join('\n', more.Prepend(fields.GetValueOrDefault("Notes", string.Empty)).Where(line => line.Length > 0)),
        };
    }

    private static List<ImportedFile> FilesOf(XElement entry, IReadOnlyDictionary<string, byte[]> files) =>
        [.. from file in entry.Elements("Binary")
            let reference = file.Element("Value")?.Attribute("Ref")?.Value
            where reference is not null && files.ContainsKey(reference)
            select new ImportedFile(file.Element("Key")!.Value, files[reference])];

    private static bool IsOneTimeCode(string field) =>
        field.Equals("otp", StringComparison.OrdinalIgnoreCase)
        || field.StartsWith("TimeOtp-", StringComparison.OrdinalIgnoreCase)
        || field.StartsWith("HmacOtp-", StringComparison.OrdinalIgnoreCase)
        || field.StartsWith("TOTP ", StringComparison.OrdinalIgnoreCase);
}
