using Hinkelstein.Core.Devices;
using Hinkelstein.Core.Passwords;
using Hinkelstein.Core.Syncing;
using Hinkelstein.Tests.Support;

namespace Hinkelstein.Tests;

public sealed class SyncTests
{
    private static readonly EntryDraft Mail = new() { Title = "Mail", UserName = "obelix", Password = "wild-boar-4711" };

    [Fact]
    public async Task Stopping_waits_for_a_conversation_that_is_just_ending()
    {
        using var laptop = await TestPerson.WithNewVault("Obelix");
        using var phone = await Network.AddDeviceAsync(laptop, "Phone");
        await using var here = new SyncHub(phone.Vault, "1");
        var there = new SyncHub(laptop.Vault, "1");
        there.Start();
        var ending = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var lastWords = new ManualResetEventSlim();
        there.Synced += (_, _) =>
        {
            ending.SetResult();
            lastWords.Wait();
        };

        await here.SyncWithAsync(laptop.Vault.DeviceId, "127.0.0.1", there.Port, default);
        await ending.Task.WaitAsync(TimeSpan.FromSeconds(10));
        var stopping = there.DisposeAsync().AsTask();
        await Task.Delay(TimeSpan.FromMilliseconds(300));

        Assert.False(stopping.IsCompleted);
        lastWords.Set();
        await stopping.WaitAsync(TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task A_new_device_of_mine_gets_everything()
    {
        using var phone = await TestPerson.WithNewVault("Obelix");
        var database = phone.Open.Databases.Create("Private");
        database.Attach(database.Add(Mail), "menhir.txt", "granite"u8);

        using var desktop = await Network.AddDeviceAsync(phone, "Desktop");

        var copy = Assert.Single(desktop.Open.Databases.All);
        var mail = Assert.Single(copy.Entries);
        using var attachment = copy.OpenAttachment(copy.AttachmentsOf(mail.Id)[0].Id)!;
        Assert.Equal("wild-boar-4711", mail.Password);
        Assert.Equal("granite"u8.ToArray(), attachment.Span.ToArray());
        Assert.Equal("Obelix", desktop.Open.Profile.UserName);
        var linked = Assert.Single(phone.Open.Devices.Mine);
        Assert.Equal(("Desktop", "2026-12-27.2"), (linked.Name, linked.AppVersion));
    }

    [Fact]
    public async Task Changes_travel_both_ways_and_different_fields_merge()
    {
        using var phone = await TestPerson.WithNewVault("Obelix");
        var id = phone.Open.Databases.Create("Private").Add(Mail);
        using var desktop = await Network.AddDeviceAsync(phone, "Desktop");

        phone.Open.Databases.All[0].Edit(id, Mail with { Password = "from-the-phone" });
        desktop.Open.Databases.All[0].Edit(id, Mail with { Notes = "from the desktop" });
        await Network.SyncAsync(phone, desktop);

        Assert.All([phone, desktop], device =>
        {
            var mail = device.Open.Databases.All[0].Find(id)!;
            Assert.Equal(("from-the-phone", "from the desktop"), (mail.Password, mail.Notes));
            Assert.Empty(mail.Conflicts);
        });
    }

    [Fact]
    public async Task Two_new_passwords_for_one_entry_are_both_kept_until_someone_decides()
    {
        using var phone = await TestPerson.WithNewVault("Obelix");
        var id = phone.Open.Databases.Create("Private").Add(Mail);
        using var desktop = await Network.AddDeviceAsync(phone, "Desktop");
        phone.Open.Databases.All[0].Edit(id, Mail with { Password = "one" });
        desktop.Open.Databases.All[0].Edit(id, Mail with { Password = "two" });
        await Network.SyncAsync(phone, desktop);

        var conflict = Assert.Single(phone.Open.Databases.All[0].Find(id)!.Conflicts);
        Assert.Equal(["one", "two"], conflict.Versions.Select(version => version.Value));

        phone.Open.Databases.All[0].ResolveConflict(id, "password", "one");
        await Network.SyncAsync(phone, desktop);

        Assert.All([phone, desktop], device =>
        {
            Assert.Equal("one", device.Open.Databases.All[0].Find(id)!.Password);
            Assert.Empty(device.Open.Databases.All[0].Find(id)!.Conflicts);
        });
    }

    [Fact]
    public async Task Locked_devices_sync_too()
    {
        using var phone = await TestPerson.WithNewVault("Obelix");
        phone.Open.Databases.Create("Private");
        using var desktop = await Network.AddDeviceAsync(phone, "Desktop");
        phone.Open.Databases.All[0].Add(Mail);
        phone.Open.Dispose();
        desktop.Open.Dispose();

        var result = await Network.SyncAsync(phone, desktop, refresh: false);

        Assert.False(result.HasNews);
        await desktop.Reopen();
        Assert.Single(desktop.Open.Databases.All[0].Entries);
    }

    [Fact]
    public async Task Both_people_see_the_same_number_when_linking()
    {
        using var obelix = await TestPerson.WithNewVault("Obelix");
        using var asterix = await TestPerson.WithNewVault("Asterix");

        var codes = await Network.LinkAsync(obelix, asterix);

        Assert.Equal(2, codes.Count);
        Assert.Single(codes.Distinct());
        Assert.Equal("Asterix", Assert.Single(obelix.Open.Devices.OfFriends).PersonName);
    }

    [Fact]
    public async Task A_friend_sees_only_the_shared_database_and_who_used_it()
    {
        using var obelix = await TestPerson.WithNewVault("Obelix");
        using var asterix = await TestPerson.WithNewVault("Asterix");
        obelix.Open.Databases.Create("Private").Add(Mail);
        var shared = obelix.Open.Databases.Create("Village");
        var id = shared.Add(Mail with { Title = "Wifi" });
        await Network.LinkAsync(obelix, asterix);

        obelix.Open.Sharing.Share(shared.Id, asterix.Vault.DeviceId, await obelix.Confirm());
        await Network.SyncAsync(obelix, asterix);
        await Network.SyncAsync(obelix, asterix);

        var copy = Assert.Single(asterix.Open.Databases.All);
        Assert.Equal(("Village", false), (copy.Name, copy.IsMine));
        copy.NoteUse(id, UseKind.Filled);
        await Network.SyncAsync(asterix, obelix);
        Assert.Equal("Asterix", Assert.Single(shared.UsesOf(id)).PersonName);
        Assert.False(asterix.Vault.HasDatabase(obelix.Open.Databases.All.First(database => database.Name == "Private").Id));
    }

    [Fact]
    public async Task Someone_without_a_name_appears_with_the_id_from_their_key()
    {
        using var obelix = await TestPerson.WithNewVault(string.Empty);
        var database = obelix.Open.Databases.Create("Private");
        var id = database.Add(Mail);
        database.NoteUse(id, UseKind.Copied);

        Assert.Equal(obelix.Open.Profile.ShortId, database.UsesOf(id)[0].PersonName);
        Assert.Matches("^[0-9A-Z]{4}-[0-9A-Z]{4}$", obelix.Open.Profile.ShortId);
    }

    [Fact]
    public async Task A_removed_friend_gets_nothing_new_and_seen_passwords_are_listed()
    {
        using var obelix = await TestPerson.WithNewVault("Obelix");
        using var asterix = await TestPerson.WithNewVault("Asterix");
        var shared = obelix.Open.Databases.Create("Village");
        var id = shared.Add(Mail);
        await Network.LinkAsync(obelix, asterix);
        obelix.Open.Sharing.Share(shared.Id, asterix.Vault.DeviceId, await obelix.Confirm());
        await Network.SyncAsync(obelix, asterix);
        await Network.SyncAsync(obelix, asterix);

        obelix.Open.Sharing.StopSharing(shared.Id, asterix.Vault.DeviceId, await obelix.Confirm());
        obelix.Open.Refresh();
        shared.Add(Mail with { Title = "New secret" });
        await Network.SyncAsync(obelix, asterix);

        Assert.Equal("Mail", Assert.Single(asterix.Open.Databases.All[0].Entries).Title);
        Assert.Equal(id, Assert.Single(obelix.Open.Sharing.PasswordsToChange(shared.Id)).Id);
        shared.Edit(id, Mail with { Password = "changed" });
        Assert.Empty(obelix.Open.Sharing.PasswordsToChange(shared.Id));
    }

    [Fact]
    public async Task Only_the_owner_can_rename_or_share_a_database()
    {
        using var obelix = await TestPerson.WithNewVault("Obelix");
        using var asterix = await TestPerson.WithNewVault("Asterix");
        var shared = obelix.Open.Databases.Create("Village");
        await Network.LinkAsync(obelix, asterix);
        obelix.Open.Sharing.Share(shared.Id, asterix.Vault.DeviceId, await obelix.Confirm());
        await Network.SyncAsync(obelix, asterix);
        await Network.SyncAsync(obelix, asterix);

        asterix.Open.Databases.All[0].Rename("Roman camp");
        await Network.SyncAsync(asterix, obelix);

        Assert.Equal("Village", shared.Name);
        var confirmation = await asterix.Confirm();
        Assert.Throws<InvalidOperationException>(() => asterix.Open.Sharing.Share(shared.Id, obelix.Vault.DeviceId, confirmation));
    }

    [Fact]
    public async Task A_removed_device_of_mine_is_turned_away()
    {
        using var phone = await TestPerson.WithNewVault("Obelix");
        phone.Open.Databases.Create("Private");
        using var desktop = await Network.AddDeviceAsync(phone, "Desktop");

        phone.Open.Devices.Remove(desktop.Vault.DeviceId, await phone.Confirm());

        Assert.Empty(phone.Open.Devices.Mine);
        await Assert.ThrowsAnyAsync<Exception>(() => Network.SyncAsync(desktop, phone).WaitAsync(TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public async Task A_removed_device_of_mine_can_be_linked_again()
    {
        using var laptop = await TestPerson.WithNewVault("Obelix");
        laptop.Open.Databases.Create("Private").Add(Mail);
        using var phone = await Network.AddDeviceAsync(laptop, "Phone");
        laptop.Open.Devices.Remove(phone.Vault.DeviceId, await laptop.Confirm());
        laptop.Open.Databases.Create("Later");

        await Network.LinkAsync(laptop, phone);
        await Network.SyncAsync(phone, laptop);
        await phone.Reopen();
        await Network.SyncAsync(phone, laptop);
        await phone.Reopen();

        Assert.Equal(["Later", "Private"], phone.Open.Databases.All.Select(database => database.Name).Order());
    }

    [Fact]
    public async Task A_key_added_on_one_device_and_another_on_the_other_both_survive()
    {
        using var phone = await TestPerson.WithNewVault("Obelix");
        phone.Open.Databases.Create("Private").Add(Mail);
        using var desktop = await Network.AddDeviceAsync(phone, "Desktop");
        var green = new FakeYubiKey();
        var red = new FakeYubiKey();
        await phone.Open.Keys.AddAsync("Green", green, await phone.Confirm(), default);
        await desktop.Open.Keys.AddAsync("Red", red, await desktop.Confirm(), default);

        await Network.SyncAsync(phone, desktop);
        await phone.Reopen();
        await Network.SyncAsync(phone, desktop);
        await desktop.Reopen();

        Assert.Equal(["Blue key", "Green", "Red"], desktop.Open.Keys.YubiKeys.Select(slot => slot.Name).Order());
        using var opened = await desktop.UnlockWith(green);
        using var alsoOpened = await desktop.UnlockWith(red);
        Assert.Single(alsoOpened.Databases.All[0].Entries);
    }

    [Fact]
    public void Nonsense_is_not_a_link_code() => Assert.False(LinkScan.IsLinkCode("https://example.com/a/b/c/d"));
}
