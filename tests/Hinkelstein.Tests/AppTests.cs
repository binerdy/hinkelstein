using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Threading;
using Hinkelstein.App.Databases;
using Hinkelstein.App.Devices;
using Hinkelstein.App.Entries;
using Hinkelstein.App.Foundation;
using Hinkelstein.App.Frame;
using Hinkelstein.App.SecurityKeys;
using Hinkelstein.App.Settings;
using Hinkelstein.App.Unlocking;
using Hinkelstein.App.Welcome;
using Hinkelstein.Core.Passwords;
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
        void Picture(string name) => Save(window, $"{language}-{name}");

        var welcome = Assert.IsType<WelcomePage>(workspace.Navigator.Current);
        welcome.UserName = "Obelix";
        Picture("1-welcome");
        await welcome.CreateCommand.ExecuteAsync(null);
        var recovery = Assert.IsType<RecoveryCodePage>(workspace.Navigator.Current);
        Picture("2-recovery");
        recovery.LastCharacters = recovery.Code[^4..];
        recovery.FinishCommand.Execute(null);

        var personal = workspace.Open.Databases.All[0];
        workspace.Change(vault =>
        {
            personal.Add(new EntryDraft { Title = "Mail", UserName = "obelix@gaul.example", Password = "granite", Website = "mail.example", Group = "Village" });
            personal.Add(new EntryDraft { Title = "Boar shop", UserName = "obelix", Password = "granite", Group = "Shops" });
            vault.Databases.Create("Family");
        });
        Assert.IsType<OverviewPage>(workspace.Navigator.Current);
        Picture("3-overview");

        workspace.Navigator.Go(new DatabasePage(workspace, personal.Id));
        Picture("4-database");
        workspace.Navigator.Go(new EntryPage(workspace, personal.Id, personal.Entries.First(entry => entry.Title == "Mail").Id));
        ((EntryPage)workspace.Navigator.Current).Fields[1].RevealCommand.Execute(null);
        Picture("5-entry");
        workspace.Navigator.Go(new EntryEditorPage(workspace, personal.Id, null, "Village") { IsGeneratorOpen = true });
        Picture("6-editor");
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
        workspace.Dialogs.CloseAll();
        Assert.False(await asking);
        workspace.Lock();
        Assert.IsType<LockedPage>(workspace.Navigator.Current);
        Picture("12-locked");
        window.Close();
    });

    [Fact]
    public Task Leaving_the_app_locks_the_vault_and_deleting_needs_the_YubiKey() => Run(async () =>
    {
        var yubiKey = new FakeYubiKey();
        var platform = new TestPlatform(this.folder, yubiKey);
        await using var workspace = new Workspace(platform, new Files(() => null), new SecretClipboard(() => null));
        workspace.Start();
        await Assert.IsType<WelcomePage>(workspace.Navigator.Current).CreateCommand.ExecuteAsync(null);
        var recovery = (RecoveryCodePage)workspace.Navigator.Current;
        recovery.LastCharacters = recovery.Code[^4..];
        recovery.FinishCommand.Execute(null);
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
        Assert.False(workspace.IsOpen);
        await Assert.IsType<LockedPage>(workspace.Navigator.Current).UnlockCommand.ExecuteAsync(null);
        Assert.True(workspace.IsOpen);
    });

    public void Dispose() => Directory.Delete(this.folder, recursive: true);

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
        new(new TestPlatform(this.folder, new FakeYubiKey()), new Files(() => null), new SecretClipboard(() => null));

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Major Code Smell", "S1144", Justification = "Called through reflection.")]
    private static class TestApp
    {
        public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App.App>()
            .UseSkia()
            .WithInterFont()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
    }
}
