using Hinkelstein.App.Foundation;
using Hinkelstein.Core.Passwords;

namespace Hinkelstein.App.Entries;

internal static class FieldName
{
    public static string Of(string field, EntryKind kind) =>
        Texts.Get(field == "password" && kind == EntryKind.RecoveryKey ? "field.recoveryKey" : $"field.{field}");
}
