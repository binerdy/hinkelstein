using System.Security.Cryptography;
using Hinkelstein.Core.Foundation.Cryptography;
using Hinkelstein.Core.Foundation.Identity;
using Hinkelstein.Core.Foundation.Records;
using Hinkelstein.Core.Keys;
using Hinkelstein.Core.Passwords;
using Hinkelstein.Core.Sharing;
using Hinkelstein.Tests.Support;

namespace Hinkelstein.Tests;

// What a thief with a linked device, a friend with bad intentions or a device in between may try.
public sealed class AttackTests
{
    private static readonly EntryDraft Mail = new() { Title = "Mail", UserName = "obelix", Password = "wild-boar-4711" };

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_forged_list_of_keys_is_ignored(bool isPretendedSuccessor)
    {
        using var obelix = await TestPerson.WithNewVault("Obelix");
        var genuine = obelix.Vault.Lock;
        using var caesar = NewPerson();
        using var keys = KeyChain.Create(TimeProvider.System);
        var forged = VaultLock.Create(genuine.Vault, genuine.Salt, genuine.Slots, keys, caesar);
        forged = isPretendedSuccessor ? forged.MergeWith(genuine, keys, caesar) : forged;

        obelix.Vault.ReceiveLock(forged);
        obelix.Vault.ReceiveLock(forged with { PersonKey = genuine.PersonKey });
        await obelix.Reopen();

        Assert.Equal(genuine.Version, obelix.Vault.Lock.Version);
        Assert.False(File.Exists(obelix.Place.PendingLockPath));
    }

    [Fact]
    public async Task A_nonsense_invitation_does_not_keep_the_vault_closed()
    {
        var (obelix, asterix, _) = await ShareVillage();
        using (obelix)
        using (asterix)
        {
            using var keys = KeyChain.Create(TimeProvider.System);
            var genuine = Invite(asterix, obelix, Database.NewId(), keys);
            obelix.Vault.SaveInvitation(genuine with { SealedKeys = RandomNumberGenerator.GetBytes(4000) });
            obelix.Vault.SaveInvitation(Invite(asterix, obelix, "me", keys));

            await obelix.Reopen();

            Assert.Single(obelix.Open.Databases.All);
            Assert.DoesNotContain(obelix.Vault.Invitations(), invitation => invitation.Recipient == obelix.Open.Session.Person.Id);
        }
    }

    [Fact]
    public async Task A_friend_cannot_claim_my_database()
    {
        var (obelix, asterix, id) = await ShareVillage();
        using (obelix)
        using (asterix)
        {
            using var keys = KeyChain.Create(TimeProvider.System);
            asterix.Vault.SaveInvitation(Invite(asterix, obelix, id, keys));

            await Network.SyncAsync(asterix, obelix, refresh: false);

            Assert.DoesNotContain(obelix.Vault.Invitations(), invitation => invitation.Recipient == obelix.Open.Session.Person.Id);
        }
    }

    [Fact]
    public async Task What_a_removed_friend_writes_later_does_not_count()
    {
        var (obelix, asterix, id) = await ShareVillage();
        using (obelix)
        using (asterix)
        {
            var mail = obelix.Open.Databases.All[0].Entries[0].Id;
            asterix.Open.Databases.All[0].Edit(mail, Mail with { Notes = "written as a friend" });
            await Network.SyncAsync(asterix, obelix);

            obelix.Open.Sharing.StopSharing(id, asterix.Vault.DeviceId, await obelix.Confirm());
            asterix.Open.Databases.All[0].Edit(mail, Mail with { Website = "https://trap.example" });
            Smuggle(asterix, obelix, id);
            obelix.Open.Refresh();
            AssertUnharmed();
            await obelix.Reopen();
            AssertUnharmed();

            void AssertUnharmed()
            {
                var entry = obelix.Open.Databases.All[0].Entries.Single();
                Assert.Equal(("written as a friend", string.Empty), (entry.Notes, entry.Website));
            }
        }
    }

    [Fact]
    public async Task A_removal_learned_from_another_device_also_undoes_later_changes()
    {
        var (phone, asterix, id) = await ShareVillage();
        using (phone)
        using (asterix)
        {
            using var desktop = await Network.AddDeviceAsync(phone, "Desktop");
            phone.Open.Sharing.StopSharing(id, asterix.Vault.DeviceId, await phone.Confirm());
            asterix.Open.Databases.All[0].Add(Mail with { Title = "Trap" });
            Smuggle(asterix, desktop, id);
            desktop.Open.Refresh();
            Assert.Equal(2, desktop.Open.Databases.All[0].Entries.Count);

            await Network.SyncAsync(phone, desktop);

            Assert.Equal("Mail", Assert.Single(desktop.Open.Databases.All[0].Entries).Title);
        }
    }

    [Fact]
    public async Task A_friend_cannot_remove_others_or_hide()
    {
        var (obelix, asterix, id) = await ShareVillage();
        using (obelix)
        using (asterix)
        {
            var records = asterix.Open.Databases.All[0].Records;
            records.Purge(new RecordKey(Members.RecordKind, asterix.Vault.DeviceId), new RecordKey(Database.InfoKind, id));
            records.Write(asterix.Vault.DeviceId, Entry.RecordKind, ("title", "nothing to see here"));
            await Network.SyncAsync(asterix, obelix);
            await obelix.Reopen();

            Assert.Equal("Village", obelix.Open.Databases.All[0].Name);
            Assert.Equal(asterix.Vault.DeviceId, Assert.Single(obelix.Open.Sharing.MembersOf(id)).Device);
        }
    }

    [Fact]
    public async Task A_change_from_the_far_future_does_not_count()
    {
        var (obelix, asterix, id) = await ShareVillage();
        using (obelix)
        using (asterix)
        {
            var mail = obelix.Open.Databases.All[0].Entries[0].Id;
            var own = asterix.Open.Session.Own;
            using var records = new Core.Foundation.Storage.RecordDatabase(
                asterix.Vault.FilesOf(id),
                asterix.Open.Session.Keyring.LoadKeys(id),
                own.Identity,
                new StampClock(new Tomorrow(TimeSpan.FromDays(3000)), own.Identity.Id),
                new DatabaseRights(id, obelix.Open.Session.Person.Id, own.Identity.Person, own.Clock));
            records.Write(mail, Entry.RecordKind, ("password", "for ever"));
            Smuggle(asterix, obelix, id);
            obelix.Open.Refresh();

            Assert.Equal("wild-boar-4711", obelix.Open.Databases.All[0].Entries[0].Password);
        }
    }

    [Fact]
    public async Task Changes_left_out_on_the_way_are_asked_for_again()
    {
        using var phone = await TestPerson.WithNewVault("Obelix");
        phone.Open.Databases.Create("Private");
        using var desktop = await Network.AddDeviceAsync(phone, "Desktop");
        var id = phone.Open.Databases.All[0].Id;
        var before = desktop.Vault.FilesOf(id).Lengths[phone.Vault.DeviceId];
        phone.Open.Databases.All[0].Add(Mail);
        var (head, changes) = phone.Vault.FilesOf(id).ChangesAfter(phone.Vault.DeviceId, before)!.Value;
        Assert.True(desktop.Vault.FilesOf(id).TryAppend(head, [.. changes.Select(change => change.Erase())]));
        desktop.Open.Refresh();
        Assert.Empty(desktop.Open.Databases.All[0].Entries);

        await Network.SyncAsync(phone, desktop);

        Assert.Equal("Mail", Assert.Single(desktop.Open.Databases.All[0].Entries).Title);
    }

    [Fact]
    public async Task Nobody_can_pass_off_my_device_as_theirs()
    {
        using var obelix = await TestPerson.WithNewVault("Obelix");
        var id = obelix.Open.Databases.Create("Private").Id;
        var (head, changes) = obelix.Vault.FilesOf(id).ChangesAfter(obelix.Vault.DeviceId, 0)!.Value;
        using var caesar = NewPerson();

        Assert.True(head.IsValidFor(id));
        Assert.False((head with { Certificate = caesar.Certify(head.Certificate.DeviceKey) }).IsValidFor(id));
        Assert.NotEmpty(changes);
    }

    [Fact]
    public async Task An_open_device_uses_new_keys_as_soon_as_they_arrive()
    {
        var (phone, asterix, id) = await ShareVillage();
        using (phone)
        using (asterix)
        {
            using var desktop = await Network.AddDeviceAsync(phone, "Desktop");
            phone.Open.Sharing.StopSharing(id, asterix.Vault.DeviceId, await phone.Confirm());
            await Network.SyncAsync(phone, desktop);

            var current = phone.Open.Databases.All[0].Records.Keys.CurrentId;

            Assert.Equal(current, desktop.Open.Databases.All[0].Records.Keys.CurrentId);
        }
    }

    private static PersonIdentity NewPerson() => new(SecretBytes.Random(KeyDerivation.KeySize));

    private static Invitation Invite(TestPerson from, TestPerson to, string database, KeyChain keys) =>
        Invitation.Create(database, keys, to.Vault.Device.Identity.Certificate, from.Open.Session.Person, from.Vault.Device.Identity.Certificate);

    // As if another member had passed the changes on.
    private static void Smuggle(TestPerson from, TestPerson to, string database)
    {
        var known = to.Vault.FilesOf(database).Lengths.GetValueOrDefault(from.Vault.DeviceId);
        var (head, changes) = from.Vault.FilesOf(database).ChangesAfter(from.Vault.DeviceId, known)!.Value;
        Assert.True(to.Vault.FilesOf(database).TryAppend(head, changes));
    }

    private static async Task<(TestPerson Owner, TestPerson Friend, string Database)> ShareVillage()
    {
        var obelix = await TestPerson.WithNewVault("Obelix");
        var asterix = await TestPerson.WithNewVault("Asterix");
        var village = obelix.Open.Databases.Create("Village");
        village.Add(Mail);
        await Network.LinkAsync(obelix, asterix);
        obelix.Open.Sharing.Share(village.Id, asterix.Vault.DeviceId, await obelix.Confirm());
        await Network.SyncAsync(obelix, asterix);
        await Network.SyncAsync(obelix, asterix);
        return (obelix, asterix, village.Id);
    }

    private sealed class Tomorrow(TimeSpan ahead) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => System.GetUtcNow() + ahead;
    }
}
