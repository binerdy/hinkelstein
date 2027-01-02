using Hinkelstein.App.Foundation;
using Hinkelstein.Core.Passwords;

namespace Hinkelstein.App.Entries;

internal static class FieldName
{
    public static string Of(string field, EntryKind kind) => (field, kind) switch
    {
        ("password", EntryKind.RecoveryKey) => Texts.Get("field.recoveryKey"),
        ("password", EntryKind.ApiKey) => Texts.Get("field.apiKey"),
        ("userName", EntryKind.ApiKey) => Texts.Get("field.account"),
        ("website", EntryKind.ApiKey) => Texts.Get("field.address"),
        _ => Texts.Get($"field.{field}"),
    };
}
