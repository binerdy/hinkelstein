using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hinkelstein.App.Foundation;
using Hinkelstein.App.Frame;
using Hinkelstein.Core.Passwords;

namespace Hinkelstein.App.Entries;

public sealed partial class EntryEditorPage : Page
{
    private readonly Workspace workspace;
    private readonly string database;
    private readonly string? id;
    private string? generated;

    public EntryEditorPage(Workspace workspace, string database, string? id, string group)
    {
        this.workspace = workspace;
        this.database = database;
        this.id = id;
        var source = workspace.Open.Databases.Find(database)!;
        this.Groups = source.Groups;
        this.Rules = new PasswordRules(source.Recipe);
        this.Rules.PropertyChanged += (_, _) => this.RenewGenerated();
        var draft = id is null ? new EntryDraft { Group = group } : source.Find(id)!;
        this.Kind = KindOption.All.First(option => option.Kind == draft.Kind);
        this.Name = draft.Title;
        this.Group = draft.Group;
        this.UserName = draft.UserName;
        this.Password = draft.Password;
        this.Website = draft.Website;
        this.Notes = draft.Notes;
        this.Certificate = draft.Certificate;
        this.PublicKey = draft.PublicKey;
        this.PrivateKey = draft.UseOnly ? string.Empty : draft.PrivateKey;
        this.IsUseOnly = draft.UseOnly;
        if (id is null)
        {
            this.Generate();
        }
    }

    public override string Title => Texts.Get(this.id is null ? "entry.new" : "entry.edit");

    public IReadOnlyList<KindOption> Kinds => KindOption.All;

    public IReadOnlyList<string> Groups { get; }

    // Start with the rules of the database; changes here count for this password only.
    public PasswordRules Rules { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLogin), nameof(IsCertificate), nameof(IsKeyPair), nameof(HasPassword))]
    public partial KindOption Kind { get; set; }

    [ObservableProperty]
    public partial string Name { get; set; }

    [ObservableProperty]
    public partial string Group { get; set; }

    [ObservableProperty]
    public partial string UserName { get; set; }

    [ObservableProperty]
    public partial string Password { get; set; }

    [ObservableProperty]
    public partial bool IsAdvancedOpen { get; set; }

    [ObservableProperty]
    public partial string Website { get; set; }

    [ObservableProperty]
    public partial string Notes { get; set; }

    [ObservableProperty]
    public partial string Certificate { get; set; }

    [ObservableProperty]
    public partial string PublicKey { get; set; }

    [ObservableProperty]
    public partial string PrivateKey { get; set; }

    [ObservableProperty]
    public partial bool IsUseOnly { get; set; }

    public bool IsLogin => this.Kind.Kind == EntryKind.Login;

    public bool IsCertificate => this.Kind.Kind == EntryKind.Certificate;

    public bool IsKeyPair => this.Kind.Kind == EntryKind.KeyPair;

    public bool HasPassword => this.IsLogin || this.IsCertificate;

    private Entry? StoredEntry => this.workspace.Open.Databases.Find(this.database)?.Find(this.id!);

    [RelayCommand]
    private void Generate()
    {
        if (this.Rules.IsUsable)
        {
            this.generated = PasswordGenerator.Generate(this.Rules.Recipe);
            this.Password = this.generated;
        }
        else
        {
            this.IsAdvancedOpen = true;
        }
    }

    [RelayCommand]
    private void ToggleAdvanced() => this.IsAdvancedOpen = !this.IsAdvancedOpen;

    [RelayCommand]
    private Task CreateKeyPairAsync(KeyPairKind kind) => this.workspace.Activity.RunAsync("busy.keyPair", async _ =>
    {
        var pair = await Task.Run(() => KeyPair.Create(kind));
        (this.PrivateKey, this.PublicKey) = (pair.PrivateKey, pair.PublicKey);
    });

    [RelayCommand]
    private Task LoadCertificateAsync() => this.LoadAsync(text => this.Certificate = text);

    [RelayCommand]
    private Task LoadPrivateKeyAsync() => this.LoadAsync(text => this.PrivateKey = text);

    [RelayCommand]
    private void Save()
    {
        if (this.Name.Trim().Length == 0)
        {
            this.workspace.Activity.Warn(Texts.Get("entry.needsTitle"));
            return;
        }

        this.workspace.Navigator.Back();
        this.workspace.Change(vault =>
        {
            var target = vault.Databases.Find(this.database)!;
            if (this.id is null)
            {
                target.Add(this.CreateDraft());
            }
            else
            {
                target.Edit(this.id, this.CreateDraft());
            }
        });
    }

    // A password the user typed or saved earlier must not vanish because of a changed rule.
    private void RenewGenerated()
    {
        if (this.Password == this.generated && this.Rules.IsUsable)
        {
            this.Generate();
        }
    }

    private EntryDraft CreateDraft()
    {
        var hiddenKey = this.id is not null && this.PrivateKey.Length == 0 && this.StoredEntry is { UseOnly: true } stored ? stored.PrivateKey : null;
        return new EntryDraft
        {
            Kind = this.Kind.Kind,
            Title = this.Name,
            Group = this.Group,
            UserName = this.IsLogin ? this.UserName : string.Empty,
            Password = this.HasPassword ? this.Password : string.Empty,
            Website = this.IsLogin ? this.Website : string.Empty,
            Notes = this.Notes,
            Certificate = this.IsCertificate ? this.Certificate : string.Empty,
            PublicKey = this.IsKeyPair ? this.PublicKey : string.Empty,
            PrivateKey = this.IsKeyPair || this.IsCertificate ? hiddenKey ?? this.PrivateKey : string.Empty,
            UseOnly = (this.IsKeyPair || this.IsCertificate) && (this.IsUseOnly || hiddenKey is not null),
        };
    }

    private Task LoadAsync(Action<string> use) => this.workspace.Activity.RunAsync("busy.open", async _ =>
    {
        if (await this.workspace.Files.OpenAsync(Texts.Get("entry.load")) is { } file)
        {
            use(file.Content.Span.StartsWith("-----"u8) ? Encoding.UTF8.GetString(file.Content.Span) : Convert.ToBase64String(file.Content.Span));
        }
    });
}
