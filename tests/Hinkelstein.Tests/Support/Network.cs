using System.Collections.Concurrent;
using Hinkelstein.Core.Devices;
using Hinkelstein.Core.Syncing;

namespace Hinkelstein.Tests.Support;

internal static class Network
{
    public static async Task<ConcurrentBag<string>> LinkAsync(TestPerson host, TestPerson guest)
    {
        var dialog = new Agreeing();
        using var offer = new LinkOffer(host.Open);
        await Task.WhenAll(
            offer.AcceptAsync(dialog, default),
            LinkScan.LinkAsync(offer.Code, guest.Open, dialog, default));
        return dialog.Codes;
    }

    public static async Task<TestPerson> AddDeviceAsync(TestPerson owner, string name)
    {
        var second = TestPerson.WithoutVault(owner.YubiKey);
        using var offer = new LinkOffer(owner.Open);
        var joining = LinkScan.JoinAsync(offer.Code, second.Place, name, new Agreeing(), default);
        await offer.AcceptAsync(new Agreeing(), default);
        second.Vault = await joining;
        await SyncAsync(owner, second);
        second.Open = await second.Vault.UnlockAsync(second.YubiKey, default);
        return second;
    }

    public static async Task<SyncResult> SyncAsync(TestPerson from, TestPerson to, bool refresh = true)
    {
        await using var here = new SyncHub(from.Vault, "2026-12-27.1");
        await using var there = new SyncHub(to.Vault, "2026-12-27.2");
        var received = new TaskCompletionSource();
        there.Synced += (_, _) => received.SetResult();
        there.Start();
        var result = await here.SyncWithAsync(to.Vault.DeviceId, "127.0.0.1", there.Port, default);
        await received.Task.WaitAsync(TimeSpan.FromSeconds(10));
        if (refresh)
        {
            from.Open.Refresh();
            to.OpenIfUnlocked?.Refresh();
        }

        return result;
    }

    internal sealed class Agreeing : ILinkDialog
    {
        public ConcurrentBag<string> Codes { get; } = [];

        public Task<bool> ConfirmAsync(string comparisonCode, string deviceName, string personName, bool isMine, CancellationToken cancellation)
        {
            this.Codes.Add(comparisonCode);
            return Task.FromResult(true);
        }
    }
}
