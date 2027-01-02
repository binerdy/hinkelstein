using CommunityToolkit.Mvvm.ComponentModel;
using Hinkelstein.App.Foundation;
using Hinkelstein.Core.Foundation.Records;
using Hinkelstein.Core.Passwords;

namespace Hinkelstein.App.Entries;

public sealed partial class ConflictRow(string name, EntryKind kind, FieldVersion version, string who, bool isUseOnly) : ObservableObject
{
    private const string Hidden = "••••••••••••";

    public string Field => name;

    public Stamp Stamp => version.Stamp;

    public string Description => Texts.Format("conflict.version", FieldName.Of(name, kind), who, Texts.Ago(version.Stamp.Time));

    public bool CanReveal => name != "passkey" && (this.IsSecret ? !isUseOnly : this.IsWithheld);

    // Only the YubiKey brings the value.
    public bool IsWithheld => version.IsWithheld && this.Opened is null;

    public string Value => this.IsWithheld || (this.IsSecret && !this.IsRevealed) ? Hidden : this.Opened ?? version.Value ?? string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Value), nameof(CanReveal))]
    public partial string? Opened { get; internal set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Value))]
    public partial bool IsRevealed { get; internal set; }

    private bool IsSecret => name is "password" or "privateKey" or "passkey";

    public bool IsSameAs(ConflictRow other) => other.Field == name && other.Stamp == this.Stamp;
}
