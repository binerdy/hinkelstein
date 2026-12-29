using System.Text.Json;
using Hinkelstein.Core.Passwords;

namespace Hinkelstein.Core.Importing;

internal static class BitwardenImport
{
    private const int Login = 1;
    private const int SecureNote = 2;
    private const int SshKey = 5;

    public static ImportResult Read(string text)
    {
        using var document = Parse(text);
        var root = document.RootElement;
        if (root.TryGetProperty("encrypted", out var encrypted) && encrypted.ValueKind == JsonValueKind.True)
        {
            throw new ImportException(ImportProblem.Encrypted);
        }

        if (!root.TryGetProperty("items", out var items))
        {
            throw new ImportException(ImportProblem.UnknownFormat);
        }

        var groups = root.TryGetProperty("folders", out var folders)
            ? folders.EnumerateArray().ToDictionary(folder => Text(folder, "id"), folder => Text(folder, "name"))
            : [];
        var entries = new List<ImportedEntry>();
        var skipped = new List<SkippedItem>();
        foreach (var item in items.EnumerateArray())
        {
            var draft = new EntryDraft
            {
                Title = Text(item, "name"),
                Notes = NotesOf(item),
                Group = groups.GetValueOrDefault(Text(item, "folderId"), string.Empty),
            };
            switch (item.GetProperty("type").GetInt32())
            {
                case Login when item.TryGetProperty("login", out var login):
                    entries.Add(new ImportedEntry(WithLogin(draft, login), []));
                    skipped.AddRange(SkippedOf(draft.Title, login));
                    break;
                case SecureNote:
                    entries.Add(new ImportedEntry(draft with { Kind = EntryKind.Note }, []));
                    break;
                case SshKey when item.TryGetProperty("sshKey", out var key):
                    entries.Add(new ImportedEntry(
                        draft with { Kind = EntryKind.KeyPair, PrivateKey = Text(key, "privateKey"), PublicKey = Text(key, "publicKey") }, []));
                    break;
                default:
                    skipped.Add(new SkippedItem(draft.Title, SkipReason.UnknownKind));
                    break;
            }
        }

        return new ImportResult(entries, skipped);
    }

    private static JsonDocument Parse(string text)
    {
        try
        {
            return JsonDocument.Parse(text);
        }
        catch (JsonException)
        {
            throw new ImportException(ImportProblem.UnknownFormat);
        }
    }

    private static EntryDraft WithLogin(EntryDraft draft, JsonElement login) => draft with
    {
        UserName = Text(login, "username"),
        Password = Text(login, "password"),
        Passkey = List(login, "fido2Credentials").Select(BitwardenPasskey.Read).FirstOrDefault(passkey => passkey is not null),
        Website = List(login, "uris").Select(uri => Text(uri, "uri")).FirstOrDefault() ?? string.Empty,
    };

    private static IEnumerable<SkippedItem> SkippedOf(string title, JsonElement login)
    {
        if (Text(login, "totp").Length > 0)
        {
            yield return new SkippedItem(title, SkipReason.OneTimeCode);
        }

        var passkeys = List(login, "fido2Credentials").Select(BitwardenPasskey.Read).ToList();
        if (passkeys.Count > 1 || passkeys.Contains(null))
        {
            yield return new SkippedItem(title, SkipReason.Passkey);
        }
    }

    private static string NotesOf(JsonElement item)
    {
        var fields = List(item, "fields").Select(field => $"{Text(field, "name")}: {Text(field, "value")}");
        return string.Join('\n', fields.Prepend(Text(item, "notes")).Where(line => line.Length > 0));
    }

    private static IEnumerable<JsonElement> List(JsonElement element, string name) =>
        element.TryGetProperty(name, out var list) && list.ValueKind == JsonValueKind.Array ? list.EnumerateArray() : [];

    private static string Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()! : string.Empty;
}
