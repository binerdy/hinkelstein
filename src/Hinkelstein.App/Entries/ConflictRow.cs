using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hinkelstein.App.Foundation;
using Hinkelstein.Core.Foundation.Records;

namespace Hinkelstein.App.Entries;

public sealed partial class ConflictRow(string name, FieldVersion version, string who, bool isUseOnly) : ObservableObject
{
    private const string Hidden = "••••••••••••";

    public string Field => name;

    public FieldVersion Version => version;

    public string Description => Texts.Format("conflict.version", Texts.Get($"field.{name}"), who, Texts.Ago(version.Stamp.Time));

    public bool CanReveal => this.IsSecret && !isUseOnly && name != "passkey";

    public string Value => this.IsSecret && !this.IsRevealed ? Hidden : version.Value ?? string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Value))]
    public partial bool IsRevealed { get; private set; }

    private bool IsSecret => name is "password" or "privateKey" or "passkey";

    [RelayCommand]
    private void Reveal() => this.IsRevealed = this.CanReveal && !this.IsRevealed;
}
