using System.Text;
using Hinkelstein.Core.Passwords;

namespace Hinkelstein.Core.Importing;

// The password stands on the first line. Everything below is up to the user, often as "name: value".
internal static class PasswordStoreEntry
{
    private const string OldGopassHeader = "GOPASS-SECRET-1.0";
    private const string OneTimeCode = "otpauth://";

    private static readonly UTF8Encoding Strict = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
    private static readonly string[] UserNames = ["username", "user", "login", "email"];
    private static readonly string[] Websites = ["url", "website", "site", "link"];
    private static readonly string[] OneTimeCodes = ["totp", "otp", "hotp"];

    public static ImportedEntry Read(string title, string group, byte[] content)
    {
        var draft = new EntryDraft { Title = title, Group = group };
        if (TextOf(content) is not { } text)
        {
            return new ImportedEntry(draft with { Kind = EntryKind.Note }) { Files = [new ImportedFile(title, content)] };
        }

        if (text.StartsWith("-----BEGIN ", StringComparison.Ordinal))
        {
            return new ImportedEntry(draft with { Kind = EntryKind.Note, Notes = text.TrimEnd() });
        }

        IReadOnlyList<string> lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        var isOldGopass = lines[0] == OldGopassHeader;
        var hasPassword = !isOldGopass && !IsOneTimeCode(lines[0]);
        draft = draft with { Password = hasPassword ? lines[0] : string.Empty };
        var notes = new List<string>();
        foreach (var line in lines.Skip(hasPassword || isOldGopass ? 1 : 0).Where(line => line != "---" && !IsOneTimeCode(line)))
        {
            var (name, value) = Split(line);
            if (isOldGopass && draft.Password.Length == 0 && Is(name, "password"))
            {
                draft = draft with { Password = value };
            }
            else if (draft.UserName.Length == 0 && Is(name, UserNames))
            {
                draft = draft with { UserName = value };
            }
            else if (draft.Website.Length == 0 && Is(name, Websites))
            {
                draft = draft with { Website = value };
            }
            else
            {
                notes.Add(line);
            }
        }

        return new ImportedEntry(draft with { Notes = string.Join('\n', notes).Trim() }) { LeftOut = lines.Any(IsOneTimeCode) ? [SkipReason.OneTimeCode] : [] };
    }

    private static bool IsOneTimeCode(string line) => line.StartsWith(OneTimeCode, StringComparison.OrdinalIgnoreCase) || Is(Split(line).Name, OneTimeCodes);

    private static bool Is(string name, params string[] names) => names.Contains(name, StringComparer.OrdinalIgnoreCase);

    private static (string Name, string Value) Split(string line) =>
        line.IndexOf(':', StringComparison.Ordinal) is var colon and > 0 ? (line[..colon].Trim(), line[(colon + 1)..].Trim()) : (string.Empty, line);

    private static string? TextOf(byte[] content)
    {
        try
        {
            var text = Strict.GetString(content);
            return text.Contains('\0', StringComparison.Ordinal) ? null : text;
        }
        catch (DecoderFallbackException)
        {
            return null;
        }
    }
}
