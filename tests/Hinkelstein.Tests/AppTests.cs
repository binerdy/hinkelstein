using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Hinkelstein.App.Databases;
using Hinkelstein.App.Devices;
using Hinkelstein.App.Entries;
using Hinkelstein.App.Foundation;
using Hinkelstein.App.Frame;
using Hinkelstein.App.Requests;
using Hinkelstein.App.SecurityKeys;
using Hinkelstein.App.Settings;
using Hinkelstein.App.Unlocking;
using Hinkelstein.App.Welcome;
using Hinkelstein.Core.Devices;
using Hinkelstein.Core.Foundation.Tunnels;
using Hinkelstein.Core.Passwords;
using Hinkelstein.Core.Shell;
using Hinkelstein.Core.Syncing;
using Hinkelstein.Core.Vaults;
using Hinkelstein.Tests.Support;

namespace Hinkelstein.Tests;

// Clicks through the real app without a screen. Pictures of every page land in .artifacts/screenshots.
public sealed class AppTests : IDisposable
{
    private static readonly string Pictures = Path.Combine(Repository.Folder, ".artifacts", "screenshots");
    private static readonly HeadlessUnitTestSession Session = HeadlessUnitTestSession.StartNew(typeof(TestApp));

    private readonly string folder = Directory.CreateTempSubdirectory("hinkelstein-app").FullName;

    [Theory]
    [InlineData("en", true, 1040, 760)]
    [InlineData("de", false, 390, 820)]
    public Task Every_page_can_be_shown(string language, bool isDark, int width, int height) => Run(async () =>
    {
        Texts.Use(language);
        Application.Current!.RequestedThemeVariant = isDark ? ThemeVariant.Dark : ThemeVariant.Light;
        await using var workspace = this.CreateWorkspace();
        workspace.Start();
        var window = new Window { Width = width, Height = height, Content = new MainView { DataContext = new MainFrame(workspace) } };
        window.Show();
        void Picture(string name)
        {
            Save(window, $"{language}-{name}");
            TouchEverything(window);
        }

        var welcome = Assert.IsType<WelcomePage>(workspace.Navigator.Current);
        welcome.UserName = "Obelix";
        Picture("1-welcome");
        await welcome.CreateCommand.ExecuteAsync(null);
        var recovery = Assert.IsType<RecoveryCodePage>(workspace.Navigator.Current);
        Picture("2-recovery");
        recovery.LastCharacters = recovery.Code[^4..];
        recovery.FinishCommand.Execute(null);

        await workspace.ChangeAsync(vault =>
        {
            var database = vault.Databases.All[0];
            database.Add(new EntryDraft { Title = "Mail", UserName = "obelix@gaul.example", Password = "granite", Website = "mail.example", Group = "Village" });
            database.Add(new EntryDraft { Title = "Boar shop", UserName = "obelix", Password = "granite", Group = "Shops" });
            vault.Databases.Create("Family");
        });
        var personal = workspace.Open.Databases.All.Single(database => database.Entries.Count > 0);
        var overview = Assert.IsType<OverviewPage>(workspace.Navigator.Current);
        Picture("3-overview");
        overview.Search = "obelix";
        Picture("3-overview-search");

        workspace.Navigator.Go(new DatabasePage(workspace, personal.Id));
        Picture("4-database");
        AssertFits(window);
        workspace.Navigator.Go(new EntryPage(workspace, personal.Id, personal.Entries.First(entry => entry.Title == "Mail").Id));
        Picture("5-entry");
        await ((EntryPage)workspace.Navigator.Current).Fields[1].RevealCommand.ExecuteAsync(null);
        Picture("5-entry-opened");
        workspace.Navigator.Go(new EntryEditorPage(workspace, personal.Id, null, "Village") { IsAdvancedOpen = true });
        Picture("6-editor");
        workspace.Navigator.Go(new EntryEditorPage(workspace, personal.Id, null, "Village") { Kind = KindOption.All.First(option => option.Kind == EntryKind.KeyPair) });
        Picture("6-editor-key-pair");
        workspace.Navigator.Go(new DatabaseSettingsPage(workspace, personal.Id));
        Picture("7-database-settings");
        workspace.Navigator.Start(new DevicesPage(workspace));
        Picture("8-devices");
        workspace.Navigator.Start(new SecurityKeysPage(workspace));
        Picture("9-keys");
        workspace.Navigator.Start(new SettingsPage(workspace));
        Picture("10-settings");

        var asking = workspace.AskAsync(new Question { Title = Texts.Format("link.mine", "Phone"), Message = Texts.Get("link.compare"), Code = "482 913", Accept = Texts.Get("link.same"), Refuse = Texts.Get("link.different") });
        Picture("11-question");
        AssertFits(window);
        workspace.Dialogs.CloseAll();
        Assert.False(await asking);
        workspace.Lock();
        Assert.IsType<LockedPage>(workspace.Navigator.Current);
        Picture("12-locked");
        window.Close();
    });

    [Fact]
    public Task Locking_the_screen_locks_the_vault_and_deleting_needs_the_YubiKey() => Run(async () =>
    {
        var yubiKey = new FakeYubiKey();
        var platform = new TestPlatform(this.folder, yubiKey);
        await using var workspace = await CreateVaultAsync(platform);
        var database = workspace.Open.Databases.All[0].Id;
        var settings = new DatabaseSettingsPage(workspace, database);
        workspace.Navigator.Go(settings);
        var touches = yubiKey.Touches;

        var refused = settings.RemoveFromDeviceCommand.ExecuteAsync(null);
        workspace.Dialogs.Current?.No();
        await refused;
        Assert.NotNull(workspace.Open.Databases.Find(database));
        var accepted = settings.RemoveFromDeviceCommand.ExecuteAsync(null);
        workspace.Dialogs.Current?.Yes();
        await accepted;
        Assert.Null(workspace.Open.Databases.Find(database));
        Assert.Equal(1, yubiKey.Touches - touches);

        platform.LeaveApp();
        Assert.True(workspace.IsOpen);
        platform.LockScreen();
        Assert.False(workspace.IsOpen);
        await Assert.IsType<LockedPage>(workspace.Navigator.Current).UnlockCommand.ExecuteAsync(null);
        Assert.True(workspace.IsOpen);
    });

    [Theory]
    [InlineData("en")]
    [InlineData("de")]
    public Task Two_devices_connect_by_code_and_settle_a_conflict(string language) => Run(async () =>
    {
        Texts.Use(language);
        var yubiKey = new FakeYubiKey();
        await using var laptop = await CreateVaultAsync(new TestPlatform(Path.Combine(this.folder, "laptop"), yubiKey));
        await laptop.ChangeAsync(vault => vault.Databases.All[0].Add(new EntryDraft { Title = "Mail", Password = "granite" }));
        var phonePlatform = new TestPlatform(Path.Combine(this.folder, "phone"), yubiKey);
        await AddPhoneAsync(laptop, phonePlatform, yubiKey, database => database.Edit(database.Entries[0].Id, database.Entries[0] with { Password = "basalt" }));
        await laptop.ChangeAsync(vault => vault.Databases.All[0].Edit(vault.Databases.All[0].Entries[0].Id, vault.Databases.All[0].Entries[0] with { Password = "marble" }));
        await using var phone = new Workspace(phonePlatform, new Files(() => null), new SecretClipboard(() => null, (_, _) => false));
        phone.Start();
        await Assert.IsType<LockedPage>(phone.Navigator.Current).UnlockCommand.ExecuteAsync(null);

        var devices = new DevicesPage(laptop);
        laptop.Navigator.Start(devices);
        var opening = devices.SyncNowCommand.ExecuteAsync(null);
        if (TunnelRelease.BuiltIn is not null)
        {
            var question = await QuestionAsync(laptop);
            Assert.True(Assert.IsType<SyncPage>(laptop.Navigator.Current).IsOpening);
            question.No();
        }

        await opening;
        var shown = Assert.IsType<SyncPage>(laptop.Navigator.Current);
        Assert.False(shown.IsOpening);
        phonePlatform.CodeInSight = shown.Code;
        var phoneDevices = new DevicesPage(phone);
        phone.Navigator.Start(phoneDevices);
        await phoneDevices.SyncNowCommand.ExecuteAsync(null);
        var scanning = Assert.IsType<SyncPage>(phone.Navigator.Current);
        await UntilAsync(() => shown.HasNews && scanning.HasNews && shown.IsConnected && scanning.IsConnected);
        Assert.Equal(Texts.Get("sync.news"), shown.Detail);
        Assert.False(shown.Conflicts.IsAny);
        ShowOnBothScreens(language, "13-sync-news", laptop, phone);
        await ShowNewsUntilAsync(Texts.Get("sync.decide"), shown, scanning);
        Assert.True(shown.Conflicts.IsAny && scanning.Conflicts.IsAny);
        Assert.Contains(shown.Conflicts.Cards.Single().Rows, row => row.Description.Contains("Phone", StringComparison.Ordinal));
        Assert.Contains(shown.Conflicts.Cards.Single().Rows, row => row.Description.Contains("Laptop", StringComparison.Ordinal));
        ShowOnBothScreens(language, "13-sync", laptop, phone);

        Assert.All(scanning.Conflicts.Cards.Single().Rows, row => Assert.True(row.IsWithheld));
        await scanning.Conflicts.RevealCommand.ExecuteAsync(scanning.Conflicts.Cards.Single().Rows[0]);
        Assert.Single(scanning.Conflicts.Cards.Single().Rows, row => row.Value is "basalt" or "marble");
        var kept = scanning.Conflicts.Cards.Single().Rows.Single(row => row.Opened == "basalt");
        await scanning.Conflicts.KeepCommand.ExecuteAsync(kept);
        await UntilAsync(() => shown.HasNews);
        await ShowNewsUntilAsync(Texts.Get("sync.same"), shown, scanning);

        Assert.False(shown.Conflicts.IsAny);
        Assert.Equal("basalt", (await OpenAsync(laptop)).Password);
        Assert.Equal("basalt", (await OpenAsync(phone)).Password);
    });

    [Theory]
    [InlineData("en")]
    [InlineData("de")]
    public Task A_new_device_is_linked_by_the_code_on_the_page(string language) => Run(async () =>
    {
        Texts.Use(language);
        var yubiKey = new FakeYubiKey();
        var laptopPlatform = new TestPlatform(Path.Combine(this.folder, "laptop"), yubiKey);
        await using var laptop = await CreateVaultAsync(laptopPlatform);
        var phonePlatform = new TestPlatform(Path.Combine(this.folder, "phone"), yubiKey);
        await using var phone = new Workspace(phonePlatform, new Files(() => null), new SecretClipboard(() => null, (_, _) => false));
        phone.Start();
        var devices = new DevicesPage(laptop);
        laptop.Navigator.Start(devices);

        var showing = devices.ShowCodeCommand.ExecuteAsync(null);
        var page = Assert.IsType<LinkPage>(laptop.Navigator.Current);
        ShowOnBothScreens(language, "19-link", laptop, laptop);
        page.State = LinkState.Opening;
        Assert.True(page.IsOpening);
        Assert.False(page.ShowsCode);
        await UntilAsync(() => page.Estimate.Percent > 0);
        ShowOnBothScreens(language, "19-link-opening", laptop, laptop);
        page.ShowEarlyCommand.Execute(null);
        Assert.True(page.ShowsCode);
        ShowOnBothScreens(language, "19-link-early", laptop, laptop);
        page.State = LinkState.Anywhere;
        Assert.False(page.IsOpening);
        Assert.True(page.ShowsCode);
        laptopPlatform.LeaveApp();
        Assert.True(laptop.IsOpen);
        Assert.Equal(TimeSpan.FromMinutes(1), laptop.Patience);
        laptop.NoteActivity();
        phonePlatform.CodeInSight = page.Code;
        var joining = Assert.IsType<WelcomePage>(phone.Navigator.Current).JoinCommand.ExecuteAsync(null);
        (await QuestionAsync(laptop)).Yes();
        (await QuestionAsync(phone)).Yes();
        await showing;
        await joining;

        Assert.IsType<LockedPage>(phone.Navigator.Current);
        Assert.True(page.State is LinkState.Linked or LinkState.Same);
        Assert.False(page.HasCode);
        Assert.Single(laptop.Open.Devices.Mine);
        ShowOnBothScreens(language, "20-linked", laptop, laptop);
        laptopPlatform.LockScreen();
        Assert.False(laptop.IsOpen);
    });

    [Theory]
    [InlineData("en")]
    [InlineData("de")]
    public Task A_phone_that_hides_the_network_asks_before_linking_and_points_it_out_later(string language) => Run(async () =>
    {
        Texts.Use(language);
        var yubiKey = new FakeYubiKey();
        var platform = new TestPlatform(Path.Combine(this.folder, "here"), yubiKey) { MayReachNetwork = false };
        await using var workspace = await CreateVaultAsync(platform);
        var overview = (OverviewPage)workspace.Navigator.Current!;
        Assert.False(overview.IsNetworkClosed);

        var devices = new DevicesPage(workspace);
        workspace.Navigator.Go(devices);
        var showing = devices.ShowCodeCommand.ExecuteAsync(null);
        var refused = await QuestionAsync(workspace);
        Assert.Equal(Texts.Get("network.refused"), refused.Title);
        ShowOnBothScreens(language, "26-network-refused", workspace, workspace);
        workspace.Lock();
        await showing;
        Assert.IsType<LockedPage>(workspace.Navigator.Current);

        await workspace.UnlockAsync();
        await AddPhoneAsync(workspace, new TestPlatform(Path.Combine(this.folder, "phone"), yubiKey), yubiKey, _ => { });
        overview = (OverviewPage)workspace.Navigator.Current;
        overview.Refresh();
        Assert.True(overview.IsNetworkClosed);
        ShowOnBothScreens(language, "27-network-closed", workspace, workspace);
        platform.WillAllowNetwork = true;
        await overview.AllowNetworkCommand.ExecuteAsync(null);
        Assert.False(overview.IsNetworkClosed);
        Assert.Equal(2, platform.NetworkQuestions);
    });

    [Theory]
    [InlineData("en")]
    [InlineData("de")]
    public Task A_removed_device_is_listed_until_it_connects(string language) => Run(async () =>
    {
        Texts.Use(language);
        var yubiKey = new FakeYubiKey();
        await using var laptop = await CreateVaultAsync(new TestPlatform(Path.Combine(this.folder, "laptop"), yubiKey));
        await AddPhoneAsync(laptop, new TestPlatform(Path.Combine(this.folder, "phone"), yubiKey), yubiKey, _ => { });
        var devices = new DevicesPage(laptop);
        laptop.Navigator.Start(devices);
        devices.Refresh();

        var removing = devices.RemoveCommand.ExecuteAsync(devices.Mine[1]);
        var question = await QuestionAsync(laptop);
        ShowOnBothScreens(language, "24-remove", laptop, laptop);
        question.Yes();
        await removing;

        Assert.Single(devices.Mine);
        Assert.Equal([Texts.Format("device.leaving", "Phone")], devices.Leaving);
        ShowOnBothScreens(language, "25-leaving", laptop, laptop);
    });

    [Theory]
    [InlineData("en")]
    [InlineData("de")]
    public Task A_removed_device_deletes_its_copy_and_both_devices_say_so(string language) => Run(async () =>
    {
        Texts.Use(language);
        var yubiKey = new FakeYubiKey();
        await using var laptop = await CreateVaultAsync(new TestPlatform(Path.Combine(this.folder, "laptop"), yubiKey));
        var phonePlatform = new TestPlatform(Path.Combine(this.folder, "phone"), yubiKey);
        await AddPhoneAsync(laptop, phonePlatform, yubiKey, database => database.Add(new EntryDraft { Title = "Mail", Password = "granite" }));
        await using var phone = new Workspace(phonePlatform, new Files(() => null), new SecretClipboard(() => null, (_, _) => false));
        phone.Start();
        await Assert.IsType<LockedPage>(phone.Navigator.Current).UnlockCommand.ExecuteAsync(null);
        var phoneId = phone.Door!.Vault.DeviceId;
        var port = phone.Sync!.Port;
        var devices = new DevicesPage(laptop);
        laptop.Navigator.Start(devices);
        devices.Refresh();

        var removing = devices.RemoveCommand.ExecuteAsync(devices.Mine[1]);
        (await QuestionAsync(laptop)).Yes();
        await removing;

        // Fails if the two have found each other already, which is just as good.
        await Task.WhenAny(laptop.Sync!.SyncWithAsync(phoneId, "127.0.0.1", port, default));
        var told = await QuestionAsync(phone);
        await UntilAsync(() => devices.Leaving.Count == 0 && laptop.Activity.HasNotice);

        Assert.Equal(Texts.Get("device.wasRemoved"), told.Title);
        Assert.Equal(Texts.Format("device.erased", "Phone"), laptop.Activity.Notice);
        Assert.IsType<WelcomePage>(phone.Navigator.Current);
        Assert.False(phone.IsOpen);
        Assert.False(Directory.Exists(phone.Place.Folder));
        ShowOnBothScreens(language, "26-removed", laptop, phone);
        told.No();
        await using var restarted = new Workspace(phonePlatform, new Files(() => null), new SecretClipboard(() => null, (_, _) => false));
        restarted.Start();
        Assert.IsType<WelcomePage>(restarted.Navigator.Current);
    });

    [Fact]
    public void The_estimate_keeps_rising_but_never_claims_to_be_finished()
    {
        int[] percents = [.. Enumerable.Range(0, 600).Select(seconds => OpeningEstimate.PercentAfter(TimeSpan.FromSeconds(seconds)))];

        Assert.Equal(0, percents[0]);
        Assert.InRange(percents[60], 60, 80);
        Assert.Equal(percents.Order(), percents);
        Assert.All(percents, percent => Assert.InRange(percent, 0, 95));
    }

    [Fact]
    public Task A_password_can_be_copied_from_the_list_unless_it_may_only_be_used() => Run(async () =>
    {
        string? copied = null;
        await using var workspace = await CreateVaultAsync(new TestPlatform(this.folder, new FakeYubiKey()) { Copied = secret => copied = secret });
        await workspace.ChangeAsync(vault =>
        {
            vault.Databases.All[0].Add(new EntryDraft { Title = "Mail", UserName = "obelix", Password = "granite" });
            vault.Databases.All[0].Add(new EntryDraft { Title = "Server", Password = "basalt", UseOnly = true });
        });
        var page = new DatabasePage(workspace, workspace.Open.Databases.All[0].Id);
        workspace.Navigator.Go(page);
        EntryItem Item(string title) => page.Sections.Single().Entries.Items.Single(item => item.Title == title);

        await page.Sections.Single().Entries.CopyUserNameCommand.ExecuteAsync(Item("Mail"));
        Assert.Equal("obelix", copied);
        Assert.Empty(workspace.Open.Databases.All[0].UsesOf(Item("Mail").Entry.Id));
        await page.Sections.Single().Entries.CopyPasswordCommand.ExecuteAsync(Item("Mail"));
        Assert.Equal("granite", copied);
        Assert.Equal(UseKind.Copied, Assert.Single(workspace.Open.Databases.All[0].UsesOf(Item("Mail").Entry.Id)).Kind);
        Assert.False(Item("Server").CanCopyPassword);
        Assert.False(Item("Server").CanCopyUserName);
    });

    [Theory]
    [InlineData("en")]
    [InlineData("de")]
    public Task The_public_key_and_both_thumbprints_of_a_certificate_can_be_copied_from_the_list(string language) => Run(async () =>
    {
        Texts.Use(language);
        string? copied = null;
        await using var workspace = await CreateVaultAsync(new TestPlatform(this.folder, new FakeYubiKey()) { Copied = secret => copied = secret });
        var pair = KeyPair.Create(KeyPairKind.P256);
        var certificate = KeyPair.CreateCertificate(pair.PrivateKey, "release", TimeProvider.System.GetUtcNow());
        using var expected = System.Security.Cryptography.X509Certificates.X509Certificate2.CreateFromPem(certificate);
        await workspace.ChangeAsync(vault =>
        {
            var personal = vault.Databases.All[0];
            personal.Add(new EntryDraft { Kind = EntryKind.KeyPair, Title = "Release key", PrivateKey = pair.PrivateKey, PublicKey = pair.PublicKey, Certificate = certificate, UseOnly = true });
            personal.Add(new EntryDraft { Kind = EntryKind.Certificate, Title = "Server", Certificate = certificate });
            personal.Add(new EntryDraft { Kind = EntryKind.KeyPair, Title = "SSH", PrivateKey = pair.PrivateKey, PublicKey = pair.PublicKey });
            personal.Add(new EntryDraft { Title = "Mail", UserName = "obelix", Password = "granite" });
        });
        var page = new DatabasePage(workspace, workspace.Open.Databases.All[0].Id);
        workspace.Navigator.Go(page);
        EntryItem Item(string title) => page.Sections.Single().Entries.Items.Single(item => item.Title == title);

        foreach (var title in (string[])["Release key", "Server"])
        {
            await page.Sections.Single().Entries.CopyPublicKeyCommand.ExecuteAsync(Item(title));
            Assert.Equal(pair.PublicKey, copied);
            await page.Sections.Single().Entries.CopyThumbprintCommand.ExecuteAsync(Item(title));
            Assert.Equal(expected.GetCertHashString(System.Security.Cryptography.HashAlgorithmName.SHA256), copied, ignoreCase: true);
            await page.Sections.Single().Entries.CopySha1ThumbprintCommand.ExecuteAsync(Item(title));
            Assert.Equal(expected.Thumbprint, copied);
            Assert.Empty(workspace.Open.Databases.All[0].UsesOf(Item(title).Entry.Id));
        }

        Assert.True(Item("SSH").CanCopyPublicKey);
        Assert.False(Item("SSH").CanCopyThumbprint);
        Assert.False(Item("Mail").CanCopyPublicKey);
        Assert.False(Item("Mail").CanCopyThumbprint);
        ShowOnBothScreens(language, "20-key-pairs", workspace, workspace);
        workspace.Navigator.Go(new EntryPage(workspace, workspace.Open.Databases.All[0].Id, Item("Server").Entry.Id));
        Assert.Contains(((EntryPage)workspace.Navigator.Current!).Fields, field => field.Label == Texts.Get("field.sha1Thumbprint") && field.Shown == expected.Thumbprint);
    });

    [Theory]
    [InlineData("en")]
    [InlineData("de")]
    public Task The_list_is_divided_into_the_groups_of_its_entries(string language) => Run(async () =>
    {
        Texts.Use(language);
        await using var workspace = await CreateVaultAsync(new TestPlatform(this.folder, new FakeYubiKey()));
        var page = new DatabasePage(workspace, workspace.Open.Databases.All[0].Id);
        workspace.Navigator.Go(page);
        string[] Shown() => [.. page.Sections.Select(section => $"{section.Name}: {string.Join(", ", section.Entries.Items.Select(item => item.Title).Order())}")];
        Assert.True(page.IsEmpty);

        await workspace.ChangeAsync(vault => vault.Databases.All[0].Add(new EntryDraft { Title = "Mail", UserName = "obelix", Password = "granite" }));
        page.Refresh();
        Assert.Equal([": Mail"], Shown());

        await workspace.ChangeAsync(vault =>
        {
            var personal = vault.Databases.All[0];
            personal.Add(new EntryDraft { Title = "Well", UserName = "obelix", Password = "granite", Group = "Village" });
            personal.Add(new EntryDraft { Title = "Boar shop", UserName = "obelix", Password = "granite", Group = "Shops" });
            personal.Add(new EntryDraft { Title = "Fish shop", UserName = "obelix", Password = "granite", Group = "Shops" });
        });
        page.Refresh();
        var without = Texts.Get("database.noGroup");
        Assert.Equal(["Shops: Boar shop, Fish shop", "Village: Well", $"{without}: Mail"], Shown());
        ShowOnBothScreens(language, "21-groups", workspace, workspace);

        page.Search = "fish";
        Assert.Equal(["Shops: Fish shop"], Shown());
        page.Search = "nothing like this";
        Assert.True(page.IsEmpty);
        page.Search = string.Empty;
        page.ChooseGroupCommand.Execute(page.Groups.Single(chip => chip.Name == "Shops"));
        Assert.Equal([": Boar shop, Fish shop"], Shown());
        page.ChooseGroupCommand.Execute(page.Groups.Single(chip => chip.Name == "Shops"));
        Assert.Equal(3, page.Sections.Count);
    });

    [Theory]
    [InlineData("en")]
    [InlineData("de")]
    public Task A_recovery_key_is_kept_hidden_and_under_its_own_name(string language) => Run(async () =>
    {
        Texts.Use(language);
        string? copied = null;
        await using var workspace = await CreateVaultAsync(new TestPlatform(this.folder, new FakeYubiKey()) { Copied = secret => copied = secret });
        var page = new DatabasePage(workspace, workspace.Open.Databases.All[0].Id);
        workspace.Navigator.Go(page);
        var editor = new EntryEditorPage(workspace, workspace.Open.Databases.All[0].Id, null) { Name = "Kram", Kind = KindOption.All.First(option => option.Kind == EntryKind.RecoveryKey) };
        workspace.Navigator.Go(editor);
        Assert.Empty(editor.StoredKey);
        editor.StoredKey = " MENHIR-1234\nDOLMEN-5678\n";
        ShowOnBothScreens(language, "28-recovery-key-editor", workspace, workspace);
        await editor.SaveCommand.ExecuteAsync(null);

        var item = page.Sections.Single().Entries.Items.Single();
        Assert.Empty(item.Entry.Password);
        Assert.Equal(Texts.Get("kind.RecoveryKey"), item.Detail);
        await page.Sections.Single().Entries.CopyPasswordCommand.ExecuteAsync(item);
        Assert.Equal("MENHIR-1234\nDOLMEN-5678", copied);
        Assert.Equal(UseKind.Copied, Assert.Single(workspace.Open.Databases.All[0].UsesOf(item.Entry.Id)).Kind);
        Assert.StartsWith(Texts.Get("field.recoveryKey"), workspace.Activity.Notice, StringComparison.Ordinal);

        // The history joins everything within one second.
        await Task.Delay(TimeSpan.FromSeconds(1.1), TestContext.Current.CancellationToken);
        editor = new EntryEditorPage(workspace, workspace.Open.Databases.All[0].Id, await OpenAsync(workspace)) { StoredKey = "MENHIR-9999" };
        workspace.Navigator.Go(editor);
        await editor.SaveCommand.ExecuteAsync(null);
        var entry = new EntryPage(workspace, workspace.Open.Databases.All[0].Id, item.Entry.Id);
        workspace.Navigator.Go(entry);
        var field = entry.Fields.Single(row => row.IsSecret);
        Assert.Equal(Texts.Get("field.recoveryKey"), field.Label);
        Assert.DoesNotContain("MENHIR", field.Shown, StringComparison.Ordinal);
        Assert.Contains(entry.History, line => line.Text.Contains(Texts.Get("field.recoveryKey"), StringComparison.Ordinal));
        ShowOnBothScreens(language, "29-recovery-key", workspace, workspace);
    });

    [Theory]
    [InlineData("en")]
    [InlineData("de")]
    public Task An_API_key_has_an_account_and_an_address_and_stays_hidden(string language) => Run(async () =>
    {
        Texts.Use(language);
        string? copied = null;
        await using var workspace = await CreateVaultAsync(new TestPlatform(this.folder, new FakeYubiKey()) { Copied = secret => copied = secret });
        var page = new DatabasePage(workspace, workspace.Open.Databases.All[0].Id);
        workspace.Navigator.Go(page);
        var editor = new EntryEditorPage(workspace, workspace.Open.Databases.All[0].Id, null) { Name = "Menhir API", Kind = KindOption.All.First(option => option.Kind == EntryKind.ApiKey) };
        workspace.Navigator.Go(editor);
        Assert.Empty(editor.StoredKey);
        (editor.UserName, editor.StoredKey, editor.Website) = ("obelix@village.example", " sk-menhir-4711\n", "https://village.example/menhir/v1");
        ShowOnBothScreens(language, "32-api-key-editor", workspace, workspace);
        await editor.SaveCommand.ExecuteAsync(null);

        var item = page.Sections.Single().Entries.Items.Single();
        Assert.Equal(("obelix@village.example", string.Empty), (item.Detail, item.Entry.Password));
        await page.Sections.Single().Entries.CopyPasswordCommand.ExecuteAsync(item);
        Assert.Equal("sk-menhir-4711", copied);
        Assert.StartsWith(Texts.Get("field.apiKey"), workspace.Activity.Notice, StringComparison.Ordinal);

        var entry = new EntryPage(workspace, workspace.Open.Databases.All[0].Id, item.Entry.Id);
        workspace.Navigator.Go(entry);
        Assert.Equal([Texts.Get("field.account"), Texts.Get("field.apiKey"), Texts.Get("field.address")], entry.Fields.Select(field => field.Label));
        Assert.Equal("https://village.example/menhir/v1", entry.Fields[2].Shown);
        Assert.DoesNotContain("menhir-4711", entry.Fields[1].Shown, StringComparison.Ordinal);
        ShowOnBothScreens(language, "33-api-key", workspace, workspace);
    });

    [Fact]
    public Task A_program_signs_only_after_two_questions_and_a_touch() => Run(async () =>
    {
        var yubiKey = new FakeYubiKey();
        await using var workspace = await CreateVaultAsync(new TestPlatform(this.folder, yubiKey));
        var personal = workspace.Open.Databases.All[0].Id;
        workspace.Navigator.Go(new EntryEditorPage(workspace, personal, null) { Kind = KindOption.All.First(option => option.Kind == EntryKind.KeyPair), Name = "release", IsUseOnly = true });
        var editor = (EntryEditorPage)workspace.Navigator.Current!;
        await editor.CreateKeyPairCommand.ExecuteAsync(KeyPairKind.P256);
        await editor.CreateCertificateCommand.ExecuteAsync(null);
        await editor.SaveCommand.ExecuteAsync(null);
        await using var desk = new RequestDesk(workspace);
        var touches = yubiKey.Touches;
        var isBusy = true;
        var isAllowed = false;

        var refused = desk.OpenAsync("java -jar signer.jar", _ => Task.CompletedTask, TestContext.Current.CancellationToken);
        (await QuestionAsync(workspace)).No();
        Assert.False(await refused);
        Assert.Equal(touches, yubiKey.Touches);
        var opened = desk.OpenAsync(
            "java -jar signer.jar",
            async vault =>
            {
                await Task.Delay(50);
                isBusy = workspace.Activity.IsBusy;
                isAllowed = await desk.AllowAsync(vault.Databases.All[0].Entries[0].Title, TestContext.Current.CancellationToken);
            },
            TestContext.Current.CancellationToken);
        var first = await QuestionAsync(workspace);
        Assert.Contains("java -jar signer.jar", first.Message, StringComparison.Ordinal);
        first.Yes();
        while (workspace.Dialogs.Current is null || workspace.Dialogs.Current == first)
        {
            await Task.Delay(10);
        }

        Assert.Contains("release", workspace.Dialogs.Current.Message, StringComparison.Ordinal);
        workspace.Dialogs.Current.Yes();

        Assert.True(await opened);
        Assert.True(isAllowed);
        Assert.False(isBusy);
        Assert.Equal(1, yubiKey.Touches - touches);
    });

    [Fact]
    public Task A_key_that_is_never_shown_survives_editing_and_gets_a_certificate() => Run(async () =>
    {
        await using var workspace = await CreateVaultAsync(new TestPlatform(this.folder, new FakeYubiKey()));
        var database = workspace.Open.Databases.All[0];
        var pair = KeyPair.Create(KeyPairKind.P256);
        await workspace.ChangeAsync(vault => vault.Databases.All[0].Add(new EntryDraft { Kind = EntryKind.KeyPair, Title = "release", PrivateKey = pair.PrivateKey, UseOnly = true }));
        workspace.Navigator.Go(new EntryEditorPage(workspace, database.Id, await OpenAsync(workspace)));
        var editor = (EntryEditorPage)workspace.Navigator.Current!;

        Assert.Empty(editor.PrivateKey);
        await editor.CreateCertificateCommand.ExecuteAsync(null);
        await editor.SaveCommand.ExecuteAsync(null);

        var entry = await OpenAsync(workspace);
        Assert.Equal(pair.PrivateKey, entry.PrivateKey);
        Assert.True(entry.UseOnly);
        Assert.StartsWith("-----BEGIN CERTIFICATE-----", entry.Certificate, StringComparison.Ordinal);
    });

    [Theory]
    [InlineData("en")]
    [InlineData("de")]
    public Task A_website_gets_a_passkey_after_a_question_and_a_touch_and_editing_keeps_it(string language) => Run(async () =>
    {
        Texts.Use(language);
        var yubiKey = new FakeYubiKey();
        await using var workspace = await CreateVaultAsync(new TestPlatform(this.folder, yubiKey));
        await using var desk = new RequestDesk(workspace);
        var window = new Window { Width = 390, Height = 820, Content = new MainView { DataContext = new MainFrame(workspace) } };
        window.Show();
        var touches = yubiKey.Touches;
        const string Wish = """{"challenge":"Y2hhbGxlbmdl","rp":{"id":"mail.example","name":"Mail"},"user":{"id":"eA","name":"obelix@gaul.example"}}""";

        var creating = desk.AnswerAsync(new PasskeyRequest("browser extension", "https://mail.example", IsNew: true, Wish), CancellationToken.None);
        var question = await QuestionAsync(workspace);
        Assert.Contains("obelix@gaul.example", question.Message, StringComparison.Ordinal);
        Save(window, $"{language}-20-passkey-question");
        question.Yes();
        Assert.Equal(ShellProblem.None, (await creating).Problem);
        Assert.Equal(1, yubiKey.Touches - touches);
        var signingIn = desk.AnswerAsync(new PasskeyRequest("browser extension", "https://mail.example", IsNew: false, """{"challenge":"Y2hhbGxlbmdl"}"""), CancellationToken.None);
        (await QuestionAsync(workspace)).No();
        Assert.Equal(ShellProblem.Refused, (await signingIn).Problem);

        var database = workspace.Open.Databases.All[0];
        Assert.Empty(Assert.Single(database.Entries).Passkey!.PrivateKey);
        var entry = await OpenAsync(workspace);
        workspace.Navigator.Go(new EntryPage(workspace, database.Id, entry.Id));
        Save(window, $"{language}-21-passkey-entry");
        var editor = new EntryEditorPage(workspace, database.Id, entry);
        workspace.Navigator.Go(editor);
        Save(window, $"{language}-22-passkey-editor");
        editor.Name = "Post";
        await editor.SaveCommand.ExecuteAsync(null);
        var renamed = await OpenAsync(workspace);
        Assert.Equal(("Post", entry.Passkey), (renamed.Title, renamed.Passkey));

        editor = new EntryEditorPage(workspace, database.Id, renamed);
        workspace.Navigator.Go(editor);
        editor.RemovePasskeyCommand.Execute(null);
        await editor.SaveCommand.ExecuteAsync(null);
        Assert.Null(workspace.Open.Databases.All[0].Entries[0].Passkey);
        window.Close();
    });

    [Fact]
    public Task Losing_sight_of_the_recovery_code_leads_to_a_new_one() => Run(async () =>
    {
        var platform = new TestPlatform(this.folder, new FakeYubiKey());
        await using var workspace = new Workspace(platform, new Files(() => null), new SecretClipboard(() => null, platform.CopySecret));
        workspace.Start();
        await Assert.IsType<WelcomePage>(workspace.Navigator.Current).CreateCommand.ExecuteAsync(null);
        var lost = Assert.IsType<RecoveryCodePage>(workspace.Navigator.Current).Code;
        Assert.Equal(TimeSpan.FromMinutes(15), workspace.Patience);

        platform.LockScreen();
        await workspace.UnlockAsync();
        var overview = Assert.IsType<OverviewPage>(workspace.Navigator.Current);
        Assert.True(overview.IsRecoveryCodeMissing);
        Assert.Equal(TimeSpan.FromMinutes(1), workspace.Patience);

        var replacing = overview.ReplaceRecoveryCodeCommand.ExecuteAsync(null);
        (await QuestionAsync(workspace)).Yes();
        await replacing;
        var recovery = Assert.IsType<RecoveryCodePage>(workspace.Navigator.Current);
        recovery.LastCharacters = recovery.Code[^4..];
        recovery.FinishCommand.Execute(null);
        Assert.Same(overview, workspace.Navigator.Current);
        Assert.False(overview.IsRecoveryCodeMissing);

        workspace.Lock();
        await workspace.UnlockAsync(lost);
        Assert.False(workspace.IsOpen);
        await workspace.UnlockAsync(recovery.Code);
        Assert.True(workspace.IsOpen);
    });

    [Fact]
    public Task The_phone_fills_and_saves_one_login_per_YubiKey_confirmation_and_the_vault_stays_locked() => Run(async () =>
    {
        const string Page = "https://shop.example";
        var yubiKey = new FakeYubiKey();
        await using var workspace = await CreateVaultAsync(new TestPlatform(this.folder, yubiKey));
        await workspace.ChangeAsync(vault => vault.Databases.All[0].Add(new EntryDraft { Title = "Boar shop", UserName = "obelix", Password = "granite", Website = "boar.example" }));
        workspace.Lock();
        var desk = new FillDesk(workspace);
        var touches = yubiKey.Touches;

        var unknown = desk.FillAsync(Page);
        var question = await QuestionAsync(workspace);
        question.Chosen = question.Choices[0];
        question.Yes();
        Assert.Equal(new FilledLogin("obelix", "granite"), await unknown);
        Assert.Equal(new FilledLogin("obelix", "granite"), await desk.FillAsync(Page));

        var saving = desk.SaveAsync(Page, "obelix", "menhir");
        (await QuestionAsync(workspace)).Yes();
        Assert.True(await saving);
        Assert.Equal(new FilledLogin("obelix", "menhir"), await desk.FillAsync(Page));
        Assert.Equal(4, yubiKey.Touches - touches);
        Assert.False(workspace.IsOpen);
    });

    [Fact]
    public Task Each_database_has_its_own_password_rules_and_one_password_can_differ() => Run(async () =>
    {
        await using var workspace = await CreateVaultAsync(new TestPlatform(this.folder, new FakeYubiKey()));
        var id = workspace.Open.Databases.All[0].Id;
        await workspace.ChangeAsync(vault => vault.Databases.Create("Other"));
        PasswordRecipe Recipe() => workspace.Open.Databases.Find(id)!.Recipe;
        var settings = new DatabaseSettingsPage(workspace, id);
        settings.Rules.Length = "4";
        await settings.SaveRulesCommand.ExecuteAsync(null);
        Assert.Equal(24, Recipe().Length);
        settings.Rules.Length = "40";
        settings.Rules.HasSymbols = false;
        await settings.SaveRulesCommand.ExecuteAsync(null);
        Assert.Equal((40, string.Empty), (Recipe().Length, Recipe().Symbols));
        Assert.Equal(new PasswordRecipe(), workspace.Open.Databases.All.Single(database => database.Id != id).Recipe);

        var editor = new EntryEditorPage(workspace, id, null);
        Assert.Equal(40, editor.Password.Length);
        Assert.All(editor.Password, character => Assert.True(char.IsAsciiLetterOrDigit(character)));
        editor.Rules.Length = "12";
        Assert.Equal(12, editor.Password.Length);
        editor.Password = "typed by hand";
        editor.Rules.Length = "50";
        Assert.Equal("typed by hand", editor.Password);
        editor.GenerateCommand.Execute(null);
        Assert.Equal(50, editor.Password.Length);
        Assert.Equal(40, Recipe().Length);
    });

    [Fact]
    public Task A_new_version_is_looked_for_once_a_day_and_installed_only_on_request() => Run(async () =>
    {
        var platform = new TestPlatform(this.folder, new FakeYubiKey()) { NewVersion = "2099-01-01.1" };
        await using var workspace = await CreateVaultAsync(platform);
        await workspace.Updates.LookIfDueAsync();
        Assert.Equal(1, platform.UpdateSearches);
        Assert.True(workspace.Updates.HasNews);
        Assert.False(platform.IsUpdated);
        ShowOnBothScreens("en", "14-update", workspace, workspace);

        workspace.Settings.Change(settings => settings with { LookedForUpdatesAt = settings.LookedForUpdatesAt - TimeSpan.FromDays(1) });
        await workspace.Updates.LookIfDueAsync();
        Assert.Equal(2, platform.UpdateSearches);
        workspace.Settings.Change(settings => settings with { LookedForUpdatesAt = null, LooksForUpdates = false });
        await workspace.Updates.LookIfDueAsync();
        Assert.Equal(2, platform.UpdateSearches);

        workspace.Lock();
        var installing = workspace.Updates.InstallCommand.ExecuteAsync(null);
        (await QuestionAsync(workspace)).Yes();
        await installing;
        Assert.True(platform.IsUpdated);
    });

    [Theory]
    [InlineData("en")]
    [InlineData("de")]
    public Task Cloudflared_is_installed_with_one_click_and_later_updated_with_another(string language) => Run(async () =>
    {
        Assert.SkipUnless(TunnelDesk.IsPossibleHere, "There is no tunnel for this computer.");
        Texts.Use(language);
        await using var workspace = await CreateVaultAsync(new TestPlatform(this.folder, new FakeYubiKey()));
        using var gitHub = new FakeGitHub();
        using var http = new HttpClient(gitHub);
        var tunnels = new TunnelDesk(workspace, http);
        await tunnels.LookIfDueAsync();
        Assert.Equal((0, Texts.Get("tunnel.missing")), (gitHub.Searches, tunnels.Status));

        await tunnels.InstallCommand.ExecuteAsync(null);
        Assert.Equal((Texts.Format("tunnel.installed", "2099.1.0"), false, Texts.Get("update.check")), (tunnels.Status, tunnels.HasNews, tunnels.NextStep));

        gitHub.Version = "2099.2.0";
        await tunnels.LookIfDueAsync();
        Assert.False(tunnels.HasNews);
        workspace.Settings.Change(settings => settings with { LookedForTunnelAt = settings.LookedForTunnelAt - TimeSpan.FromDays(1) });
        await tunnels.LookIfDueAsync();
        Assert.Equal(("2099.1.0", true, Texts.Format("update.offer", "2099.2.0")), (tunnels.Installed, tunnels.HasNews, tunnels.NextStep));

        await workspace.Tunnels.FindAsync(default);
        workspace.Settings.Change(settings => settings with { NewestVersion = "2099-01-01.1" });
        workspace.Navigator.Start(new SettingsPage(workspace));
        ShowOnBothScreens(language, "15-tunnel", workspace, workspace);

        await tunnels.InstallCommand.ExecuteAsync(null);
        Assert.Equal(("2099.2.0", false), (tunnels.Installed, tunnels.HasNews));

        gitHub.Version = "2099.1.5";
        await tunnels.InstallCommand.ExecuteAsync(null);
        Assert.Equal("2099.2.0", tunnels.Installed);

        gitHub.IsOffline = true;
        await tunnels.InstallCommand.ExecuteAsync(null);
        Assert.Equal((Texts.Get("problem.internet"), "2099.2.0"), (workspace.Activity.Notice, tunnels.Installed));
    });

    [Fact]
    public Task Several_databases_go_into_one_file_and_the_dialogs_start_in_the_chosen_folder() => Run(async () =>
    {
        var exports = Directory.CreateDirectory(Path.Combine(this.folder, "exports")).FullName;
        var (storage, starts) = TestStorage.Create(exports);
        await using var workspace = await CreateVaultAsync(new TestPlatform(this.folder, new FakeYubiKey()), storage);
        await workspace.ChangeAsync(vault =>
        {
            vault.Databases.Create("Family").Add(new EntryDraft { Title = "Wifi", Password = "granite" });
            vault.Databases.Create("Work");
        });
        var overview = (OverviewPage)workspace.Navigator.Current!;

        overview.ExportCommand.Execute(null);
        var page = Assert.IsType<ExportPage>(workspace.Navigator.Current);
        Assert.All(page.Databases, option => Assert.True(option.IsChosen));
        ShowOnBothScreens("en", "15-export", workspace, workspace);
        page.Databases.Single(option => option.Name == "Work").IsChosen = false;
        await new SettingsPage(workspace).ChooseTransferFolderCommand.ExecuteAsync(null);
        var exporting = page.ExportCommand.ExecuteAsync(null);
        var question = await QuestionAsync(workspace);
        Assert.DoesNotContain("Work", question.Message, StringComparison.Ordinal);
        question.Yes();
        await exporting;

        Assert.Same(overview, workspace.Navigator.Current);
        Assert.StartsWith("Hinkelstein-", Path.GetFileName(Directory.GetFiles(exports).Single()), StringComparison.Ordinal);
        var deleting = workspace.ConfirmAsync(new Question { Title = "Delete" }, confirmation => workspace.Open.Databases.DeleteEverywhere(page.Databases.Single(option => option.Name == "Family").Id, confirmation));
        (await QuestionAsync(workspace)).Yes();
        Assert.True(await deleting);
        await overview.ImportCommand.ExecuteAsync(null);
        Assert.Equal("Wifi", workspace.Open.Databases.All.Single(database => database.Name == "Family").Entries.Single().Title);
        Assert.Equal(["exports", "exports"], starts);
    });

    [Theory]
    [InlineData("en")]
    [InlineData("de")]
    public Task Only_the_ticked_entries_of_a_file_are_imported(string language) => Run(async () =>
    {
        Texts.Use(language);
        var old = Directory.CreateDirectory(Path.Combine(this.folder, "old")).FullName;
        await File.WriteAllTextAsync(
            Path.Combine(old, "Chrome.csv"),
            "name,url,username,password,otpauth,folder\nMail,https://mail.example,obelix,a,otpauth://x,Village\nWifi,,,b,,Village / Gate\nBank,,asterix,c,otpauth://y,\nShop,,,d,,\n");
        await using var workspace = await CreateVaultAsync(new TestPlatform(this.folder, new FakeYubiKey()), TestStorage.Create(old).Provider);
        var overview = (OverviewPage)workspace.Navigator.Current!;
        await overview.ImportCommand.ExecuteAsync(null);
        var page = Assert.IsType<ImportPage>(workspace.Navigator.Current);
        Assert.True(page.AreAllChosen);
        Assert.Single(workspace.Open.Databases.All);

        page.AreAllChosen = false;
        await page.ImportCommand.ExecuteAsync(null);
        Assert.Equal(Texts.Get("import.nothing"), workspace.Activity.Notice);
        workspace.Activity.CloseNotice();
        page.Search = "village";
        page.AreAllChosen = true;
        Assert.Equal(["Mail", "Wifi"], page.Visible.Select(option => option.Title));
        page.Search = string.Empty;
        Assert.Null(page.AreAllChosen);
        Assert.Equal(Texts.Format("import.do", 2), page.ImportText);
        ShowOnBothScreens(language, "27-import", workspace, workspace);
        var importing = page.ImportCommand.ExecuteAsync(null);
        var done = await QuestionAsync(workspace);

        Assert.Contains($"Mail: {Texts.Get("import.skipped.OneTimeCode")}", done.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("Bank", done.Message, StringComparison.Ordinal);
        Assert.Same(overview, workspace.Navigator.Current);
        done.Yes();
        await importing;
        Assert.Equal(["Mail", "Wifi"], workspace.Open.Databases.All.Single(database => database.Name == "Chrome").Entries.Select(entry => entry.Title).Order());
    });

    [Theory]
    [InlineData("en")]
    [InlineData("de")]
    public Task Entries_of_pass_go_into_the_chosen_database(string language) => Run(async () =>
    {
        Texts.Use(language);
        await using var gpg = await TestGnuPG.CreateAsync();
        var store = Directory.CreateDirectory(Path.Combine(this.folder, "store")).FullName;
        await gpg.WriteStoreAsync(store, new Dictionary<string, string> { ["Village/mail"] = "granite\nuser: obelix", ["wifi"] = "potion" });
        await File.WriteAllTextAsync(Path.Combine(store, "theirs.gpg"), "x");
        await using var workspace = await CreateVaultAsync(new TestPlatform(this.folder, new FakeYubiKey()) { HasShell = true }, TestStorage.Create(store).Provider);
        var mine = workspace.Open.Databases.All.Single();
        var asking = ((OverviewPage)workspace.Navigator.Current!).ImportCommand.ExecuteAsync(null);
        var where = await QuestionAsync(workspace);
        Assert.Equal([Texts.Get("import.file"), Texts.Get("import.store")], where.Choices.Select(choice => choice.Title));
        ShowOnBothScreens(language, "28-import-where", workspace, workspace);
        where.No();
        await asking;

        var desk = new ImportDesk(workspace);
        await desk.ImportStoreAsync(null);
        Assert.Equal(Texts.Get("import.problem.NoGnuPG"), workspace.Activity.Notice);
        workspace.Activity.CloseNotice();
        await desk.ImportStoreAsync(gpg.Gpg);
        var page = Assert.IsType<ImportPage>(workspace.Navigator.Current);
        page.Visible.Single(option => option.Title == "wifi").IsChosen = false;
        page.Target = page.Targets.Single(target => target.Id == mine.Id);
        var importing = page.ImportCommand.ExecuteAsync(null);
        var done = await QuestionAsync(workspace);
        ShowOnBothScreens(language, "29-imported", workspace, workspace);
        done.Yes();
        await importing;

        Assert.Contains($"theirs: {Texts.Get("import.skipped.OtherKey")}", done.Message, StringComparison.Ordinal);
        Assert.EndsWith(Texts.Get("import.storeStays"), done.Message, StringComparison.Ordinal);
        Assert.Single(workspace.Open.Databases.All);
        var entry = await OpenAsync(workspace);
        Assert.Equal(("mail", "Village", "obelix", "granite"), (entry.Title, entry.Group, entry.UserName, entry.Password));
    });

    [Fact]
    public Task A_long_list_to_import_opens_at_once() => Run(async () =>
    {
        var old = Directory.CreateDirectory(Path.Combine(this.folder, "old")).FullName;
        await File.WriteAllTextAsync(Path.Combine(old, "Edge.csv"), "name,password\n" + string.Concat(Enumerable.Range(0, 5000).Select(number => $"Entry {number},x\n")));
        await using var workspace = await CreateVaultAsync(new TestPlatform(this.folder, new FakeYubiKey()), TestStorage.Create(old).Provider);
        await ((OverviewPage)workspace.Navigator.Current!).ImportCommand.ExecuteAsync(null);
        var window = new Window { Width = 390, Height = 820, Content = new MainView { DataContext = new MainFrame(workspace) } };
        window.Show();

        Assert.InRange(window.GetVisualDescendants().OfType<CheckBox>().Count(), 5, 100);
        window.Close();
    });

    [Theory]
    [InlineData("en")]
    [InlineData("de")]
    public Task A_certificate_warns_before_it_expires(string language) => Run(async () =>
    {
        Texts.Use(language);
        await using var workspace = await CreateVaultAsync(new TestPlatform(this.folder, new FakeYubiKey()));
        var pair = KeyPair.Create(KeyPairKind.P256);
        string EndingIn(int days) => KeyPair.CreateCertificate(pair.PrivateKey, "web", TimeProvider.System.GetUtcNow().AddYears(-50).AddDays(days));
        await workspace.ChangeAsync(vault =>
        {
            var database = vault.Databases.All[0];
            database.Add(new EntryDraft { Kind = EntryKind.Certificate, Title = "Fine", Certificate = EndingIn(40) });
            database.Add(new EntryDraft { Kind = EntryKind.Certificate, Title = "Soon", Certificate = EndingIn(20) });
            database.Add(new EntryDraft { Kind = EntryKind.Certificate, Title = "Over", Certificate = EndingIn(-3) });
            database.Add(new EntryDraft { Kind = EntryKind.Certificate, Title = "Unreadable", Certificate = "granite" });
        });
        var overview = (OverviewPage)workspace.Navigator.Current!;

        Assert.Equal(["Over", "Soon"], overview.Expiring.Items.Select(item => item.Title).Order());
        ShowOnBothScreens(language, "16-expiring", workspace, workspace);
        overview.Expiring.OpenCommand.Execute(overview.Expiring.Items.Single(item => item.Title == "Soon"));
        Assert.True(Assert.IsType<EntryPage>(workspace.Navigator.Current).HasWarning);
        ShowOnBothScreens(language, "17-expiring-entry", workspace, workspace);
        workspace.Navigator.Go(new EntryPage(workspace, workspace.Open.Databases.All[0].Id, workspace.Open.Databases.All[0].Entries.Single(entry => entry.Title == "Fine").Id));
        Assert.False(((EntryPage)workspace.Navigator.Current).HasWarning);
        Assert.Contains(((EntryPage)workspace.Navigator.Current).Fields, field => field.Label == Texts.Get("field.validUntil"));
    });

    [Fact]
    public Task A_missing_or_old_backup_is_pointed_out_until_there_is_a_new_one() => Run(async () =>
    {
        var backups = Directory.CreateDirectory(Path.Combine(this.folder, "backups")).FullName;
        await using var workspace = await CreateVaultAsync(new TestPlatform(this.folder, new FakeYubiKey()), TestStorage.Create(backups).Provider);
        var overview = (OverviewPage)workspace.Navigator.Current!;
        Assert.False(overview.HasBackupReminder);
        await workspace.ChangeAsync(vault => vault.Databases.All[0].Add(new EntryDraft { Title = "Mail" }));
        Assert.Equal(Texts.Get("backup.missing"), overview.BackupReminder);
        ShowOnBothScreens("en", "18-backup", workspace, workspace);

        await new SettingsPage(workspace).ChooseBackupFolderCommand.ExecuteAsync(null);
        overview.Refresh();
        Assert.False(overview.HasBackupReminder);
        Assert.Single(Directory.GetFiles(backups));

        Directory.Move(backups, backups + "-away");
        await workspace.BackUpIfDueAsync();
        Assert.False(overview.HasBackupReminder);
        workspace.Settings.Change(settings => settings with { BackedUpAt = settings.BackedUpAt - TimeSpan.FromDays(8) });
        overview.Refresh();
        Assert.True(overview.HasBackupReminder);
        Directory.Move(backups + "-away", backups);
        await workspace.BackUpIfDueAsync();
        Assert.False(overview.HasBackupReminder);
    });

    [Fact]
    public Task A_firmware_unknown_at_first_is_filled_in_by_a_later_unlock() => Run(async () =>
    {
        var yubiKey = new FakeYubiKey { Firmware = null };
        await using var workspace = await CreateVaultAsync(new TestPlatform(this.folder, yubiKey));
        Assert.Null(workspace.Open.Keys.YubiKeys[0].Firmware);
        workspace.Lock();
        yubiKey.Firmware = "5.7.1";
        await workspace.UnlockAsync();
        Assert.Equal("5.7.1", workspace.Open.Keys.YubiKeys[0].Firmware);
        Assert.False(workspace.Open.IsOutdated);
        workspace.Lock();
        await workspace.UnlockAsync();
        Assert.True(workspace.IsOpen);
    });

    [Fact]
    public Task A_vault_that_opens_after_the_user_has_left_locks_again() => Run(async () =>
    {
        var platform = new TestPlatform(this.folder, new FakeYubiKey());
        await using var workspace = await CreateVaultAsync(platform);
        workspace.Lock();
        platform.IsScreenLocked = true;
        await workspace.UnlockAsync();
        Assert.False(workspace.IsOpen);
    });

    [Theory]
    [InlineData("en")]
    [InlineData("de")]
    public Task The_list_stays_open_without_secrets_and_one_touch_opens_one_entry(string language) => Run(async () =>
    {
        Texts.Use(language);
        string? copied = null;
        var yubiKey = new FakeYubiKey();
        var platform = new TestPlatform(this.folder, yubiKey) { Copied = secret => copied = secret };
        await using var workspace = await CreateVaultAsync(platform);
        await workspace.ChangeAsync(vault =>
        {
            vault.Databases.All[0].Add(new EntryDraft { Title = "Mail", UserName = "obelix", Password = "granite", Notes = "under the menhir" });
            vault.Databases.All[0].Add(new EntryDraft { Title = "Wifi", Password = "basalt" });
        });
        var database = workspace.Open.Databases.All[0];
        Assert.True(workspace.Open.IsResting);
        Assert.All(database.Entries, entry => Assert.Equal((string.Empty, string.Empty, true), (entry.Password, entry.Notes, entry.HasPassword)));
        var page = new EntryPage(workspace, database.Id, database.Entries[0].Id);
        workspace.Navigator.Go(page);
        FieldRow Row(string name) => page.Fields.Single(row => row.Name == name);
        var touches = yubiKey.Touches;

        await Row("userName").CopyCommand.ExecuteAsync(null);
        Assert.Equal(("obelix", touches), (copied, yubiKey.Touches));
        Assert.DoesNotContain("menhir", Row("notes").Shown, StringComparison.Ordinal);
        ShowOnBothScreens(language, "30-closed-entry", workspace, workspace);
        await Row("password").CopyCommand.ExecuteAsync(null);
        Assert.Equal(("granite", touches + 1), (copied, yubiKey.Touches));
        Assert.Equal("under the menhir", Row("notes").Shown);
        Assert.NotEqual("granite", Row("password").Shown);
        await Row("password").RevealCommand.ExecuteAsync(null);
        Assert.Equal(("granite", touches + 1), (Row("password").Shown, yubiKey.Touches));
        Assert.True(workspace.Open.IsResting);
        Assert.Equal(UseKind.Copied, Assert.Single(workspace.Open.Databases.All[0].UsesOf(database.Entries[0].Id)).Kind);
        ShowOnBothScreens(language, "31-opened-entry", workspace, workspace);

        workspace.PutAway();
        Assert.Same(page, workspace.Navigator.Current);
        Assert.Null(Row("password").Value);
        Assert.NotEqual("granite", Row("password").Shown);
        await Row("password").RevealCommand.ExecuteAsync(null);
        Assert.Equal(("granite", touches + 2), (Row("password").Shown, yubiKey.Touches));
        workspace.Navigator.Back();
        Assert.Empty(page.Fields);
    });

    [Fact]
    public Task Without_the_YubiKey_nothing_changes_and_an_edit_is_not_lost() => Run(async () =>
    {
        var yubiKey = new FakeYubiKey();
        await using var workspace = await CreateVaultAsync(new TestPlatform(this.folder, yubiKey));
        var editor = new EntryEditorPage(workspace, workspace.Open.Databases.All[0].Id, null) { Name = "Mail", Password = "granite" };
        workspace.Navigator.Go(editor);

        yubiKey.IsMissing = true;
        await editor.SaveCommand.ExecuteAsync(null);
        Assert.Same(editor, workspace.Navigator.Current);
        Assert.Empty(workspace.Open.Databases.All[0].Entries);
        Assert.Equal("granite", editor.Password);

        yubiKey.IsMissing = false;
        await editor.SaveCommand.ExecuteAsync(null);
        Assert.IsType<OverviewPage>(workspace.Navigator.Current);
        Assert.Equal("granite", (await OpenAsync(workspace)).Password);
    });

    [Fact]
    public Task An_editor_nobody_uses_closes_and_the_list_closes_where_the_screen_lock_goes_unnoticed() => Run(async () =>
    {
        var yubiKey = new FakeYubiKey();
        await using var workspace = await CreateVaultAsync(new TestPlatform(Path.Combine(this.folder, "windows"), yubiKey));
        await workspace.ChangeAsync(vault => vault.Databases.All[0].Add(new EntryDraft { Title = "Mail", Password = "granite" }));
        workspace.Navigator.Go(new EntryEditorPage(workspace, workspace.Open.Databases.All[0].Id, await OpenAsync(workspace)));
        workspace.PutAway();
        Assert.IsType<OverviewPage>(workspace.Navigator.Current);
        Assert.Equal(Texts.Get("entry.editClosed"), workspace.Activity.Notice);
        workspace.PutAway();
        Assert.True(workspace.IsOpen);

        await using var elsewhere = await CreateVaultAsync(new TestPlatform(Path.Combine(this.folder, "linux"), yubiKey) { NoticesScreenLock = false });
        elsewhere.PutAway();
        Assert.False(elsewhere.IsOpen);
    });

    [Fact]
    public Task With_the_recovery_code_everything_stays_open_until_there_is_a_new_YubiKey() => Run(async () =>
    {
        var yubiKey = new FakeYubiKey();
        var platform = new TestPlatform(this.folder, yubiKey);
        await using var workspace = new Workspace(platform, new Files(() => null), new SecretClipboard(() => null, platform.CopySecret));
        workspace.Start();
        await Assert.IsType<WelcomePage>(workspace.Navigator.Current).CreateCommand.ExecuteAsync(null);
        var code = Assert.IsType<RecoveryCodePage>(workspace.Navigator.Current).Code;
        workspace.PutAway();
        Assert.False(workspace.IsOpen);

        await workspace.UnlockAsync(code);
        var touches = yubiKey.Touches;
        Assert.False(workspace.Open.IsResting);
        Assert.True(await workspace.ChangeAsync(vault => vault.Databases.All[0].Add(new EntryDraft { Title = "Mail", Password = "granite" })));
        Assert.Equal("granite", (await OpenAsync(workspace)).Password);
        Assert.Equal(touches, yubiKey.Touches);
        workspace.PutAway();
        Assert.False(workspace.IsOpen);

        await workspace.UnlockAsync(code);
        workspace.TrustYubiKeyAgain();
        Assert.True(workspace.Open.IsResting);
    });

    public void Dispose() => Directory.Delete(this.folder, recursive: true);

    private static async Task<Entry> OpenAsync(Workspace workspace)
    {
        Entry? entry = null;
        Assert.True(await workspace.WakeAsync(_ =>
        {
            entry = workspace.Open.Databases.All.SelectMany(database => database.Entries).Single();
            return Task.CompletedTask;
        }));
        return entry!;
    }

    // Changes may arrive one by one.
    private static async Task ShowNewsUntilAsync(string detail, params SyncPage[] pages)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        while (pages.Any(page => page.HasNews || page.Detail != detail))
        {
            foreach (var page in pages.Where(page => page.HasNews))
            {
                await page.ShowNewsCommand.ExecuteAsync(null);
            }

            await Task.Delay(20, timeout.Token);
        }
    }

    private static async Task<Workspace> CreateVaultAsync(IPlatform platform, IStorageProvider? storage = null)
    {
        var workspace = new Workspace(platform, new Files(() => storage), new SecretClipboard(() => null, platform.CopySecret));
        workspace.Start();
        await Assert.IsType<WelcomePage>(workspace.Navigator.Current).CreateCommand.ExecuteAsync(null);
        var recovery = (RecoveryCodePage)workspace.Navigator.Current;
        recovery.LastCharacters = recovery.Code[^4..];
        recovery.FinishCommand.Execute(null);
        return workspace;
    }

    // Colours for hovering and focus are looked up only then, and a missing one ends the app.
    private static void TouchEverything(Window window)
    {
        foreach (var control in window.GetVisualDescendants().OfType<InputElement>().Where(control => control.IsEffectivelyVisible && control.IsEffectivelyEnabled).ToList())
        {
            if (control.TranslatePoint(control.Bounds.WithX(0).WithY(0).Center, window) is { } center && new Rect(window.ClientSize).Contains(center))
            {
                window.MouseMove(center);
                control.Focus();
                Dispatcher.UIThread.RunJobs();
            }
        }
    }

    // Whatever is wider than the window gets cut off without a word.
    private static void AssertFits(Window window)
    {
        var screen = new Rect(window.ClientSize);
        Assert.All(window.GetVisualDescendants().OfType<Button>().Where(button => button.IsEffectivelyVisible), button =>
        {
            var corner = button.TranslatePoint(default, window)!.Value;
            Assert.InRange(corner.X, 0, screen.Width - button.Bounds.Width);
        });
    }

    // The phone changes something before it ever meets the laptop again.
    private static async Task AddPhoneAsync(Workspace laptop, TestPlatform phone, FakeYubiKey yubiKey, Action<Database> change)
    {
        using var offer = new LinkOffer(laptop.Open, null, link => Dispatcher.UIThread.InvokeAsync(async () =>
        {
            LinkedDevice? linked = null;
            Assert.True(await laptop.WakeAsync(async _ => linked = await link(laptop.Open)));
            return linked!;
        }));
        var place = new VaultPlace(Path.Combine(phone.DataFolder, "vault"), phone.Protection, TimeProvider.System);
        var joining = LinkScan.JoinAsync(offer.Code, place, "Phone", new Network.Agreeing(), default);
        await offer.AcceptAsync(new Network.Agreeing(), default);
        using var vault = await joining;
        await using (var hub = new SyncHub(vault, "1"))
        {
            await hub.SyncWithAsync(laptop.Door!.Vault.DeviceId, "127.0.0.1", laptop.Sync!.Port, default);
        }

        using var open = await vault.UnlockAsync(new YubiKeyOpener(yubiKey), default);
        change(open.Databases.All[0]);
    }

    private static void ShowOnBothScreens(string language, string name, Workspace laptop, Workspace phone)
    {
        foreach (var (device, workspace, width) in new[] { ("laptop", laptop, 1040), ("phone", phone, 390) })
        {
            var window = new Window { Width = width, Height = 820, Content = new MainView { DataContext = new MainFrame(workspace) } };
            window.Show();
            Save(window, $"{language}-{name}-{device}");
            AssertFits(window);
            window.Close();
        }
    }

    private static async Task UntilAsync(Func<bool> isSo)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        while (!isSo())
        {
            await Task.Delay(20, timeout.Token);
        }
    }

    private static async Task<Question> QuestionAsync(Workspace workspace)
    {
        while (workspace.Dialogs.Current is null)
        {
            await Task.Delay(10);
        }

        return workspace.Dialogs.Current;
    }

    private static Task Run(Func<Task> test) => Session.Dispatch(
        async () =>
        {
            await test();
            return true;
        },
        TestContext.Current.CancellationToken);

    private static void Save(Window window, string name)
    {
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        using var picture = window.CaptureRenderedFrame();
        Assert.NotNull(picture);
        Directory.CreateDirectory(Pictures);
        picture.Save(Path.Combine(Pictures, $"{name}.png"), PngBitmapEncoderOptions.Default);
    }

    private Workspace CreateWorkspace() =>
        new(new TestPlatform(this.folder, new FakeYubiKey()), new Files(() => null), new SecretClipboard(() => null, (_, _) => false));

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Major Code Smell", "S1144", Justification = "Called through reflection.")]
    private static class TestApp
    {
        public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App.App>()
            .UseSkia()
            .WithInterFont()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
    }
}
