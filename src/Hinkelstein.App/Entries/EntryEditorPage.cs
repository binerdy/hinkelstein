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
    private readonly Entry? entry;
    private string? generated;

    // Without an entry it writes a new one. An entry has to come with its secrets, because saving replaces them.
    public EntryEditorPage(Workspace workspace, string database, Entry? entry, string group = "")
    {
        this.workspace = workspace;
        this.database = database;
        this.entry = entry;
        var source = workspace.Open.Databases.Find(database)!;
        this.Groups = source.Groups;
        this.Rules = new PasswordRules(source.Recipe);
        this.Rules.PropertyChanged += (_, _) => this.RenewGenerated();
        var draft = entry ?? new EntryDraft { Group = group };
        this.Kind = KindOption.All.First(option => option.Kind == draft.Kind);
        this.Name = draft.Title;
        this.Group = draft.Group;
        this.UserName = draft.UserName;
        this.Password = draft.Password;
        this.StoredKey = draft.Password;
        this.Website = draft.Website;
        this.Notes = draft.Notes;
        this.Certificate = draft.Certificate;
        this.PublicKey = draft.PublicKey;
        this.PrivateKey = draft.UseOnly ? string.Empty : draft.PrivateKey;
        this.IsUseOnly = draft.UseOnly;
        this.Passkey = draft.Passkey;
        if (entry is null)
        {
            this.Generate();
        }
    }

    public override string Title => Texts.Get(this.entry is null ? "entry.new" : "entry.edit");

    public IReadOnlyList<KindOption> Kinds => KindOption.All;

    public IReadOnlyList<string> Groups { get; }

    // Start with the rules of the database; changes here count for this password only.
    public PasswordRules Rules { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLogin), nameof(IsCertificate), nameof(IsKeyPair), nameof(HasPassword), nameof(HasStoredKey), nameof(HasAccount))]
    [NotifyPropertyChangedFor(nameof(UserNameLabel), nameof(WebsiteLabel), nameof(StoredKeyLabel), nameof(StoredKeyHelp))]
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
    public partial string StoredKey { get; set; }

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

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPasskey), nameof(PasskeyName))]
    public partial Passkey? Passkey { get; private set; }

    public bool HasPasskey => this.Passkey is not null;

    public string PasskeyName => this.Passkey is { } passkey ? $"{passkey.Site} · {passkey.UserName}" : string.Empty;

    public bool IsLogin => this.Kind.Kind == EntryKind.Login;

    public bool IsCertificate => this.Kind.Kind == EntryKind.Certificate;

    public bool IsKeyPair => this.Kind.Kind == EntryKind.KeyPair;

    public bool HasPassword => this.IsLogin || this.IsCertificate;

    // A key that another app or website made, so there is nothing to generate.
    public bool HasStoredKey => this.Kind.Kind is EntryKind.RecoveryKey or EntryKind.ApiKey;

    public bool HasAccount => this.Kind.Kind is EntryKind.Login or EntryKind.ApiKey;

    public string UserNameLabel => FieldName.Of("userName", this.Kind.Kind);

    public string WebsiteLabel => FieldName.Of("website", this.Kind.Kind);

    public string StoredKeyLabel => FieldName.Of("password", this.Kind.Kind);

    public string StoredKeyHelp => this.Kind.Kind == EntryKind.ApiKey ? Texts.Get("entry.apiKeyHelp") : Texts.Get("entry.recoveryKeyHelp");

    // A key that is never shown leaves its field empty, and an empty field must not delete it.
    private string? HiddenKey => this.PrivateKey.Length == 0 && this.entry is { UseOnly: true } stored ? stored.PrivateKey : null;

    // Nobody may find an open password here later.
    public override void Forget()
    {
        this.workspace.Navigator.Back();
        this.workspace.Activity.Warn(Texts.Get("entry.editClosed"));
    }

    private static bool IsText(ReadOnlySpan<byte> content) => content.StartsWith("-----"u8);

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
        this.Take(pair);
    });

    [RelayCommand]
    private Task LoadCertificateAsync() => this.LoadAsync(text => this.Certificate = text);

    [RelayCommand]
    private Task LoadPrivateKeyAsync() => this.workspace.Activity.RunAsync("busy.open", async cancellation =>
    {
        if (await this.workspace.Files.OpenAsync(Texts.Get("entry.load")) is not { } file)
        {
            return;
        }

        if (IsText(file.Content.Span))
        {
            this.PrivateKey = Encoding.UTF8.GetString(file.Content.Span);
            return;
        }

        var question = new Question { Title = Texts.Get("keyStore.title"), Message = Texts.Get("keyStore.help"), InputLabel = Texts.Get("field.password"), IsSecret = true };
        if (await this.workspace.Dialogs.AskAsync(question, cancellation))
        {
            this.Take(await Task.Run(() => KeyPair.Import(file.Content.Span, question.Input), cancellation));
        }
    });

    [RelayCommand]
    private Task CreateCertificateAsync() => this.workspace.Activity.RunAsync("busy.open", _ =>
    {
        this.Certificate = KeyPair.CreateCertificate(this.HiddenKey ?? this.PrivateKey, this.Name.Trim() is { Length: > 0 } name ? name : Texts.Get("entry.untitled"), TimeProvider.System.GetUtcNow());
        return Task.CompletedTask;
    });

    [RelayCommand]
    private void RemovePasskey() => this.Passkey = null;

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (this.Name.Trim().Length == 0)
        {
            this.workspace.Activity.Warn(Texts.Get("entry.needsTitle"));
            return;
        }

        var draft = this.CreateDraft();
        var isSaved = await this.workspace.ChangeAsync(vault =>
        {
            var target = vault.Databases.Find(this.database)!;
            if (this.entry is null)
            {
                target.Add(draft);
            }
            else
            {
                target.Edit(this.entry.Id, draft);
            }
        });
        if (isSaved && this.workspace.Navigator.Current == this)
        {
            this.workspace.Navigator.Back();
        }
    }

    // A password the user typed or saved earlier must not vanish because of a changed rule.
    private void RenewGenerated()
    {
        if (this.Password == this.generated && this.Rules.IsUsable)
        {
            this.Generate();
        }
    }

    // The certificate belongs to the key, so an old one goes with the old key.
    private void Take(KeyPair pair) =>
        (this.PrivateKey, this.PublicKey, this.Certificate) = (pair.PrivateKey, pair.PublicKey, pair.Certificate);

    private EntryDraft CreateDraft()
    {
        var hiddenKey = this.HiddenKey;
        return new EntryDraft
        {
            Kind = this.Kind.Kind,
            Title = this.Name,
            Group = this.Group,
            UserName = this.HasAccount ? this.UserName : string.Empty,
            Password = (this.HasStoredKey, this.HasPassword) switch
            {
                (true, _) => this.StoredKey.Trim(),
                (_, true) => this.Password,
                _ => string.Empty,
            },
            Website = this.HasAccount ? this.Website : string.Empty,
            Notes = this.Notes,
            Passkey = this.Passkey,
            Certificate = this.IsCertificate || this.IsKeyPair ? this.Certificate : string.Empty,
            PublicKey = this.IsKeyPair ? this.PublicKey : string.Empty,
            PrivateKey = this.IsKeyPair || this.IsCertificate ? hiddenKey ?? this.PrivateKey : string.Empty,
            UseOnly = (this.IsKeyPair || this.IsCertificate) && (this.IsUseOnly || hiddenKey is not null),
        };
    }

    private Task LoadAsync(Action<string> use) => this.workspace.Activity.RunAsync("busy.open", async _ =>
    {
        if (await this.workspace.Files.OpenAsync(Texts.Get("entry.load")) is { } file)
        {
            use(IsText(file.Content.Span) ? Encoding.UTF8.GetString(file.Content.Span) : Convert.ToBase64String(file.Content.Span));
        }
    });
}
