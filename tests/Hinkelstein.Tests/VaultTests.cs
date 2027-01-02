using System.Security.Cryptography;
using Hinkelstein.Core.Foundation.Records;
using Hinkelstein.Core.Foundation.SecurityKeys;
using Hinkelstein.Core.Passwords;
using Hinkelstein.Core.Vaults;
using Hinkelstein.Tests.Support;

namespace Hinkelstein.Tests;

public sealed class VaultTests
{
    private static readonly EntryDraft Mail = new() { Title = "Mail", UserName = "obelix", Password = "wild-boar-4711", Website = "https://mail.example" };

    [Fact]
    public async Task Everything_is_there_again_after_unlocking()
    {
        using var obelix = await TestPerson.WithNewVault("Obelix");
        var database = obelix.Open.Databases.Create("Private");
        var entry = database.Add(Mail with { Group = "Village" });
        database.Attach(entry, "menhir.txt", "granite"u8);
        database.NoteUse(entry, UseKind.Copied);

        await obelix.Reopen();

        var reopened = Assert.Single(obelix.Open.Databases.All);
        var mail = Assert.Single(reopened.Entries);
        Assert.Equal(("Private", "Mail", "wild-boar-4711", "Village"), (reopened.Name, mail.Title, mail.Password, mail.Group));
        Assert.Equal("Obelix", Assert.Single(reopened.UsesOf(mail.Id)).PersonName);
        Assert.NotNull(mail.LastUsedAt);
        using var attachment = reopened.OpenAttachment(Assert.Single(reopened.AttachmentsOf(mail.Id)).Id)!;
        Assert.Equal("granite"u8.ToArray(), attachment.Span.ToArray());
    }

    [Fact]
    public async Task Nothing_readable_reaches_the_disk()
    {
        using var obelix = await TestPerson.WithNewVault("Obelix");
        var database = obelix.Open.Databases.Create("Secret plans");
        database.Attach(database.Add(Mail), "menhir.txt", "granite"u8);

        var files = obelix.AllFilesAsText();

        Assert.All(["Secret plans", "obelix", "Obelix", "wild-boar", "mail.example", "menhir", "granite"], secret => Assert.DoesNotContain(secret, files, StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_resting_vault_keeps_the_names_but_no_secret_and_no_key()
    {
        using var obelix = await TestPerson.WithNewVault("Obelix");
        var database = obelix.Open.Databases.Create("Private");
        var pair = KeyPair.Create(KeyPairKind.P256);
        var id = database.Add(Mail with { Notes = "under the menhir" });
        database.Edit(id, Mail with { Password = "roast-boar-0815", Notes = "under the menhir" });
        database.Add(new EntryDraft { Kind = EntryKind.KeyPair, Title = "Server", PrivateKey = pair.PrivateKey, PublicKey = pair.PublicKey, Certificate = pair.PrivateKey });
        database.Add(new EntryDraft { Title = "Shop", Passkey = new Passkey("id", "shop.example", "user", "obelix", "passkey-private") { Secret = "passkey-secret" } });
        database.Attach(id, "map.txt", "granite"u8);
        await obelix.Reopen();
        database = obelix.Open.Databases.All[0];
        var session = obelix.Open.Session;
        string[] secrets =
        [
            "wild-boar-4711", "roast-boar-0815", "under the menhir", "passkey-private", "passkey-secret", "PRIVATE KEY", Convert.ToBase64String(session.Person.Seed),
            .. database.Records.Keys.Export().Values.Select(Convert.ToBase64String), .. session.OpenedBy.Keys.Export().Values.Select(Convert.ToBase64String),
            .. database.Records.Book.OfKind("attachment").Select(attachment => attachment["key"]!),
        ];
        Assert.All(secrets, secret => Assert.Contains(MemoryOf.TextsIn(obelix.Open), text => text.Contains(secret, StringComparison.Ordinal)));

        obelix.Open.Rest();

        var texts = MemoryOf.TextsIn(obelix.Open).ToList();
        Assert.All(secrets, secret => Assert.DoesNotContain(texts, text => text.Contains(secret, StringComparison.Ordinal)));
        var mail = database.Find(id)!;
        Assert.Equal(("Private", "Mail", "obelix", "https://mail.example", true), (database.Name, mail.Title, mail.UserName, mail.Website, mail.HasPassword));
        Assert.Equal("shop.example", database.Entries.Single(entry => entry.Title == "Shop").Passkey!.Site);
        Assert.Equal(pair.PublicKey, database.Entries.Single(entry => entry.Title == "Server").PublicKey);
        Assert.Equal(2, database.HistoryOf(id).Count(edit => edit.Field == "password"));
        Assert.Equal("map.txt", Assert.Single(database.AttachmentsOf(id)).Name);
    }

    [Fact]
    public async Task A_resting_vault_writes_nothing()
    {
        using var obelix = await TestPerson.WithNewVault("Obelix");
        var database = obelix.Open.Databases.Create("Private");
        var id = database.Add(Mail);
        obelix.Open.Rest();
        var before = obelix.AllFilesAsText();

        Assert.Throws<InvalidOperationException>(() => database.Add(Mail));
        Assert.Throws<InvalidOperationException>(() => database.Edit(id, database.Find(id)! with { Title = "Post" }));
        Assert.Throws<InvalidOperationException>(() => database.NoteUse(id, UseKind.Copied));
        Assert.Throws<InvalidOperationException>(() => obelix.Open.Databases.Create("Work"));
        Assert.Throws<InvalidOperationException>(() => obelix.Open.Profile.Rename("Asterix"));
        Assert.Throws<InvalidOperationException>(() => obelix.Open.Keys.Rename(obelix.Open.Keys.YubiKeys[0].Id, "Red key"));
        Assert.Throws<InvalidOperationException>(obelix.Open.Refresh);
        Assert.Equal(before, obelix.AllFilesAsText());

        await obelix.Reopen();
        Assert.Equal("wild-boar-4711", Assert.Single(obelix.Open.Databases.All[0].Entries).Password);
    }

    [Fact]
    public async Task A_conflict_between_secrets_is_still_known_while_resting()
    {
        using var obelix = await TestPerson.WithNewVault("Obelix");
        var database = obelix.Open.Databases.Create("Private");
        var id = database.Add(Mail);
        var book = database.Records.Book;
        var stamp = book.Find("entry", id)!.ChangedAt;
        book.Apply(new Change(stamp with { Ticks = stamp.Ticks + 1 }, id, "entry", new Dictionary<string, FieldWrite> { ["password"] = new("menhir", []) }), obelix.Open.Session.PersonId);

        obelix.Open.Rest();

        var conflict = Assert.Single(database.Find(id)!.Conflicts);
        Assert.Equal("password", conflict.Field);
        Assert.All(conflict.Versions, version => Assert.Equal((null, true), (version.Value, version.IsWithheld)));
    }

    [Fact]
    public async Task What_arrives_while_the_vault_wakes_is_not_missed()
    {
        using var obelix = await TestPerson.WithNewVault("Obelix");
        obelix.Open.Databases.Create("Private");
        using var door = new VaultDoor(obelix.Vault, obelix.YubiKey);
        door.Enter(await obelix.UnlockWith(obelix.YubiKey));
        door.Rest();
        using var screen = new HeldContext();

        var waking = screen.Start(() => door.WakeAsync(new SlowOpener(obelix.YubiKey), default));
        var finish = screen.Next();
        obelix.Open.Databases.All[0].Add(Mail);
        door.NoteNews();
        finish();
        await waking;

        Assert.False(door.HasNews);
        Assert.Equal("Mail", Assert.Single(door.Open!.Databases.All[0].Entries).Title);
    }

    [Fact]
    public async Task A_foreign_YubiKey_does_not_open_the_vault()
    {
        using var obelix = await TestPerson.WithNewVault("Obelix");
        await Assert.ThrowsAsync<SecurityKeyException>(() => obelix.UnlockWith(new FakeYubiKey()));
    }

    [Fact]
    public async Task A_recovery_code_with_a_wrong_last_character_is_refused()
    {
        using var obelix = await TestPerson.WithNewVault("Obelix");
        var wrongEndings = "0123456789ABCDEFGHJKMNPQRSTVWXYZ".Where(ending => ending != obelix.RecoveryCode[^1]);

        foreach (var ending in wrongEndings)
        {
            await Assert.ThrowsAsync<WrongRecoveryCodeException>(() => obelix.UnlockWith(obelix.RecoveryCode[..^1] + ending));
        }
    }

    [Fact]
    public async Task The_recovery_code_opens_the_vault_until_it_is_replaced()
    {
        using var obelix = await TestPerson.WithNewVault("Obelix");
        (await obelix.UnlockWith(obelix.RecoveryCode)).Dispose();

        var newCode = obelix.Open.Keys.ReplaceRecoveryCode(await obelix.Confirm());

        await Assert.ThrowsAsync<WrongRecoveryCodeException>(() => obelix.UnlockWith(obelix.RecoveryCode));
        (await obelix.UnlockWith(newCode)).Dispose();
    }

    [Fact]
    public async Task A_second_YubiKey_can_be_added_and_the_first_removed()
    {
        using var obelix = await TestPerson.WithNewVault("Obelix");
        obelix.Open.Databases.Create("Private").Add(Mail);
        var second = new FakeYubiKey();
        Assert.True(obelix.Open.Keys.HasTooFewKeys);

        await obelix.Open.Keys.AddAsync("Green key", second, await obelix.Confirm(), default);
        obelix.Open.Keys.Remove(obelix.Open.Keys.YubiKeys.First(slot => slot.Name == "Blue key").Id, await obelix.Confirm());

        await Assert.ThrowsAsync<SecurityKeyException>(() => obelix.UnlockWith(obelix.YubiKey));
        using var reopened = await obelix.UnlockWith(second);
        Assert.Equal("wild-boar-4711", Assert.Single(reopened.Databases.All[0].Entries).Password);
        Assert.Throws<InvalidOperationException>(() => reopened.Keys.Remove(reopened.Keys.YubiKeys[0].Id, new Confirmation()));
    }

    [Fact]
    public async Task Rotating_a_YubiKey_replaces_its_secret()
    {
        using var obelix = await TestPerson.WithNewVault("Obelix");
        var before = Assert.Single(obelix.Open.Keys.YubiKeys);

        await obelix.Open.Keys.RotateAsync(before.Id, obelix.YubiKey, await obelix.Confirm(), default);
        await obelix.Reopen();

        var after = Assert.Single(obelix.Open.Keys.YubiKeys);
        Assert.Equal(before.Name, after.Name);
        Assert.False(before.Credential.Span.SequenceEqual(after.Credential.Span));
    }

    [Fact]
    public async Task One_touch_confirms_one_destructive_action()
    {
        using var obelix = await TestPerson.WithNewVault("Obelix");
        var first = obelix.Open.Databases.Create("First").Id;
        var second = obelix.Open.Databases.Create("Second").Id;
        var confirmation = await obelix.Confirm();

        obelix.Open.Databases.DeleteEverywhere(first, confirmation);

        Assert.Throws<InvalidOperationException>(() => obelix.Open.Databases.DeleteEverywhere(second, confirmation));
        await obelix.Reopen();
        Assert.Equal("Second", Assert.Single(obelix.Open.Databases.All).Name);
    }

    [Fact]
    public async Task Emptying_the_recycle_bin_erases_the_entry_from_the_log()
    {
        using var obelix = await TestPerson.WithNewVault("Obelix");
        var database = obelix.Open.Databases.Create("Private");
        var entry = database.Add(Mail);
        database.Attach(entry, "menhir.txt", "granite"u8);
        database.MoveToRecycleBin(entry);
        Assert.Empty(database.Entries);
        var sizeBefore = obelix.AllFilesAsText().Length;

        database.EmptyRecycleBin(await obelix.Confirm());

        Assert.Empty(database.RecycleBin);
        Assert.True(obelix.AllFilesAsText().Length < sizeBefore);
        await obelix.Reopen();
        Assert.Empty(obelix.Open.Databases.All[0].RecycleBin);
    }

    [Fact]
    public async Task Old_passwords_stay_in_the_history()
    {
        using var obelix = await TestPerson.WithNewVault("Obelix");
        var database = obelix.Open.Databases.Create("Private");
        var entry = database.Add(Mail);

        database.Edit(entry, Mail with { Password = "roman-helmet-12" });

        Assert.Equal(
            ["roman-helmet-12", "wild-boar-4711"],
            database.HistoryOf(entry).Where(edit => edit.Field == "password").Select(edit => edit.Value));
        Assert.Empty(database.Find(entry)!.Conflicts);
    }

    [Fact]
    public async Task Changing_a_log_from_outside_is_noticed()
    {
        using var obelix = await TestPerson.WithNewVault("Obelix");
        var database = obelix.Open.Databases.Create("Private");
        database.Add(Mail);
        var log = Directory.EnumerateFiles(Path.Combine(obelix.Place.DatabasesFolder, database.Id), "*.log").Single();
        var lines = await File.ReadAllLinesAsync(log);
        obelix.Lock();

        await File.WriteAllLinesAsync(log, [lines[1], lines[0], .. lines[2..]]);

        await obelix.Reopen();
        Assert.Empty(obelix.Open.Databases.All);
        Assert.Equal(1, obelix.Open.Databases.DamagedCount);
    }

    [Fact]
    public async Task A_smuggled_in_key_slot_is_noticed()
    {
        using var obelix = await TestPerson.WithNewVault("Obelix");
        var slots = obelix.Vault.Lock.Slots;
        obelix.Vault.SaveLock(obelix.Vault.Lock with { Slots = [slots[0], slots[1] with { Name = "Caesar" }] });

        await Assert.ThrowsAnyAsync<CryptographicException>(() => obelix.UnlockWith(obelix.YubiKey));
    }
}
