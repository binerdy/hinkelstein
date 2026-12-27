using Hinkelstein.App.Foundation;
using Hinkelstein.Core.Foundation.Records;

namespace Hinkelstein.App.Entries;

public sealed record ConflictRow(string Field, FieldVersion Version, string Who)
{
    public string Description => Texts.Format("conflict.version", Texts.Get($"field.{this.Field}"), this.Who, Texts.Ago(this.Version.Stamp.Time));

    public string Value => this.Version.Value ?? string.Empty;
}
