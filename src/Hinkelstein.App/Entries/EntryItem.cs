using Hinkelstein.App.Foundation;
using Hinkelstein.Core.Passwords;

namespace Hinkelstein.App.Entries;

public sealed record EntryItem(Database Database, Entry Entry, bool ShowsDatabase)
{
    public string Title => this.Entry.Title.Length > 0 ? this.Entry.Title : Texts.Get("entry.untitled");

    public string Initial => this.Title[..1].ToUpper(Texts.Culture);

    public string Detail
    {
        get
        {
            var about = this.Entry.UserName.Length > 0 ? this.Entry.UserName : Texts.Get($"kind.{this.Entry.Kind}");
            var important = this.Warning.Length > 0 ? this.Warning : about;
            return this.ShowsDatabase ? $"{this.Database.Name} · {important}" : important;
        }
    }

    public string Warning { get; } = CertificateExpiry.Warn(Entry);

    public string PublicKey => this.Entry.PublicKey.Length > 0 ? this.Entry.PublicKey : KeyPair.PublicKeyOf(this.Entry.Certificate);

    public string Thumbprint => KeyPair.ThumbprintOf(this.Entry.Certificate);

    public string Sha1Thumbprint => KeyPair.Sha1ThumbprintOf(this.Entry.Certificate);

    public string LastUsed => this.Entry.LastUsedAt is null ? string.Empty : Texts.Ago(this.Entry.LastUsedAt);

    public bool CanCopyUserName => this.Entry.UserName.Length > 0;

    public bool CanCopyPassword => this.Entry.HasPassword && !this.Entry.UseOnly;

    public bool CanCopyPublicKey => this.PublicKey.Length > 0;

    public bool CanCopyThumbprint => this.Thumbprint.Length > 0;

    public string CopyUserNameText => this.Entry.Kind == EntryKind.ApiKey ? Texts.Get("entry.copyAccount") : Texts.Get("entry.copyUserName");

    public string CopyPasswordText => this.Entry.Kind switch
    {
        EntryKind.RecoveryKey => Texts.Get("entry.copyRecoveryKey"),
        EntryKind.ApiKey => Texts.Get("entry.copyApiKey"),
        _ => Texts.Get("entry.copyPassword"),
    };

    public bool HasConflict => this.Entry.Conflicts.Count > 0;

    public bool NeedsAttention => this.HasConflict || this.Warning.Length > 0;

    public bool Matches(string search) =>
        search.Split(' ', StringSplitOptions.RemoveEmptyEntries).All(word =>
            new[] { this.Entry.Title, this.Entry.UserName, this.Entry.Website, this.Entry.Group }
                .Any(text => text.Contains(word, StringComparison.CurrentCultureIgnoreCase)));
}
