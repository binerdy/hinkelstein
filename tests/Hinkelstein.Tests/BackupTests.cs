using Hinkelstein.Core.Backups;
using Hinkelstein.Core.Passwords;
using Hinkelstein.Core.Vaults;
using Hinkelstein.Tests.Support;

namespace Hinkelstein.Tests;

public sealed class BackupTests : IDisposable
{
    private static readonly EntryDraft Mail = new() { Title = "Mail", Password = "wild-boar-4711" };

    private readonly DirectoryInfo folder = Directory.CreateTempSubdirectory("hinkelstein-backups");

    private BackupDirectory Folder => new(this.folder.FullName);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_lost_vault_comes_back_from_its_backup(bool withRecoveryCode)
    {
        using var obelix = await TestPerson.WithNewVault("Obelix");
        var database = obelix.Open.Databases.Create("Private");
        database.Attach(database.Add(Mail), "menhir.txt", "granite"u8);
        obelix.Open.Dispose();
        await new BackupKeeper(obelix.Vault, this.Folder).BackUpAsync(default);

        using var replacement = TestPerson.WithoutVault(obelix.YubiKey);
        IVaultOpener opener = withRecoveryCode ? new RecoveryCodeOpener(obelix.RecoveryCode) : new YubiKeyOpener(obelix.YubiKey);
        await using var backup = File.OpenRead(this.folder.EnumerateFiles().Single().FullName);
        replacement.Vault = await Restorer.RestoreAsync(backup, replacement.Place, "New phone", opener, default);
        await replacement.Reopen();

        var entry = Assert.Single(replacement.Open.Databases.All[0].Entries);
        Assert.Equal("wild-boar-4711", entry.Password);
        Assert.Single(replacement.Open.Databases.All[0].AttachmentsOf(entry.Id));
        Assert.NotEqual(obelix.Vault.DeviceId, replacement.Vault.DeviceId);
        replacement.Open.Databases.All[0].Add(Mail with { Title = "Written after the restore" });
    }

    [Fact]
    public async Task Backups_happen_once_a_day_only_after_changes_and_old_ones_go()
    {
        using var obelix = await TestPerson.WithNewVault("Obelix");
        var keeper = new BackupKeeper(obelix.Vault, this.Folder);

        Assert.True(await keeper.BackUpIfDueAsync(default));
        obelix.Open.Databases.Create("Private");
        Assert.False(await keeper.BackUpIfDueAsync(default));

        var original = this.folder.EnumerateFiles().Single();
        var prefix = original.Name[..^"yyyy-MM-dd-HHmmss.hinkelstein".Length];
        for (var day = 10; day < 22; day++)
        {
            original.CopyTo(Path.Combine(this.folder.FullName, $"{prefix}2025-01-{day}-120000.hinkelstein"));
        }

        await keeper.BackUpAsync(default);
        Assert.Equal(BackupKeeper.KeptBackups, this.folder.EnumerateFiles().Count());
    }

    [Fact]
    public async Task A_damaged_backup_is_recognised()
    {
        using var obelix = await TestPerson.WithNewVault("Obelix");
        await new BackupKeeper(obelix.Vault, this.Folder).BackUpAsync(default);
        var path = this.folder.EnumerateFiles().Single().FullName;
        var bytes = await File.ReadAllBytesAsync(path);
        bytes[200] ^= 1;

        using var replacement = TestPerson.WithoutVault(obelix.YubiKey);
        using var damaged = new MemoryStream(bytes);
        await Assert.ThrowsAsync<BackupDamagedException>(() =>
            Restorer.RestoreAsync(damaged, replacement.Place, "Phone", new YubiKeyOpener(obelix.YubiKey), default));
    }

    [Fact]
    public async Task An_export_holds_only_the_chosen_databases()
    {
        using var obelix = await TestPerson.WithNewVault("Obelix");
        obelix.Open.Databases.Create("Private").Add(Mail);
        var village = obelix.Open.Databases.Create("Village");
        village.Add(Mail with { Title = "Wifi" });
        using var export = new MemoryStream();

        await Exporter.ExportAsync(obelix.Open, [village.Id], export, await obelix.Confirm(), default);
        obelix.Open.Databases.DeleteEverywhere(village.Id, await obelix.Confirm());
        export.Position = 0;
        var imported = await Restorer.ImportAsync(export, obelix.Open, new YubiKeyOpener(obelix.YubiKey), default);

        Assert.Equal("Village", Assert.Single(imported).Name);
        Assert.Equal(["Private", "Village"], obelix.Open.Databases.All.Select(database => database.Name));
        Assert.Equal("Wifi", Assert.Single(imported[0].Entries).Title);
    }

    [Fact]
    public async Task A_damaged_database_comes_back_from_its_export()
    {
        using var obelix = await TestPerson.WithNewVault("Obelix");
        var village = obelix.Open.Databases.Create("Village");
        village.Add(Mail);
        using var export = new MemoryStream();
        await Exporter.ExportAsync(obelix.Open, [village.Id], export, await obelix.Confirm(), default);
        obelix.Lock();
        var log = Directory.EnumerateFiles(Path.Combine(obelix.Place.DatabasesFolder, village.Id), "*.log").Single();
        await File.WriteAllLinesAsync(log, (await File.ReadAllLinesAsync(log, default)).Reverse(), default);
        await obelix.Reopen();
        Assert.Equal(1, obelix.Open.Databases.DamagedCount);
        export.Position = 0;

        await Restorer.ImportAsync(export, obelix.Open, new YubiKeyOpener(obelix.YubiKey), default);

        Assert.Equal(0, obelix.Open.Databases.DamagedCount);
        Assert.Equal(Mail.Title, Assert.Single(Assert.Single(obelix.Open.Databases.All).Entries).Title);
    }

    [Fact]
    public async Task An_export_from_another_vault_becomes_a_database_of_mine()
    {
        var yubiKey = new FakeYubiKey();
        using var old = await TestPerson.WithNewVault("Obelix", yubiKey);
        var village = old.Open.Databases.Create("Village");
        village.Attach(village.Add(Mail), "menhir.txt", "granite"u8);
        using var export = new MemoryStream();
        await Exporter.ExportAsync(old.Open, [village.Id], export, await old.Confirm(), default);
        using var fresh = await TestPerson.WithNewVault("Obelix", yubiKey);
        export.Position = 0;

        var imported = Assert.Single(await Restorer.ImportAsync(export, fresh.Open, new YubiKeyOpener(yubiKey), default));

        Assert.True(imported.IsMine);
        Assert.Single(imported.AttachmentsOf(Assert.Single(imported.Entries).Id));
    }

    public void Dispose() => this.folder.Delete(recursive: true);
}
