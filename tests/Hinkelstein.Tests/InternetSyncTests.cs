using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using Hinkelstein.Core.Devices;
using Hinkelstein.Core.Foundation.Cryptography;
using Hinkelstein.Core.Foundation.Tunnels;
using Hinkelstein.Core.Passwords;
using Hinkelstein.Core.Syncing;
using Hinkelstein.Core.Syncing.Internet;
using Hinkelstein.Tests.Support;

namespace Hinkelstein.Tests;

public sealed class InternetSyncTests
{
    [Fact]
    public async Task Devices_sync_inside_a_web_connection_in_both_directions()
    {
        using var laptop = await TestPerson.WithNewVault("Obelix");
        laptop.Open.Databases.Create("Village");
        using var phone = await Network.AddDeviceAsync(laptop, "Phone");
        laptop.Open.Databases.All[0].Add(new EntryDraft { Title = "From the laptop" });
        phone.Open.Databases.All[0].Add(new EntryDraft { Title = "From the phone" });
        await using var here = new SyncHub(laptop.Vault, "1");
        await using var there = new SyncHub(phone.Vault, "1");
        using var invitation = new SyncInvitation(here, laptop.Vault);
        var received = new TaskCompletionSource<string>();
        here.Synced += (_, synced) => received.TrySetResult(synced.Device);

        await using (var stream = await WebSocketDoor.KnockAsync(new Uri($"ws://127.0.0.1:{invitation.Port}/sync", UriKind.Absolute), default))
        {
            await there.SyncWithAsync(laptop.Vault.DeviceId, stream, null, default);
        }

        Assert.Equal(phone.Vault.DeviceId, await received.Task.WaitAsync(TimeSpan.FromSeconds(10)));
        laptop.Open.Refresh();
        phone.Open.Refresh();
        Assert.Equal(["From the laptop", "From the phone"], laptop.Open.Databases.All[0].Entries.Select(entry => entry.Title).Order());
        Assert.Equal(["From the laptop", "From the phone"], phone.Open.Databases.All[0].Entries.Select(entry => entry.Title).Order());
    }

    [Fact]
    public async Task A_new_device_is_linked_and_gets_its_databases_inside_a_web_connection()
    {
        using var laptop = await TestPerson.WithNewVault("Obelix");
        laptop.Open.Databases.Create("Village").Add(new EntryDraft { Title = "From the laptop" });
        await using var here = new SyncHub(laptop.Vault, "1");
        using var offer = new LinkOffer(laptop.Open, here);
        using var phone = TestPerson.WithoutVault(laptop.YubiKey);
        var door = new Uri($"ws://127.0.0.1:{offer.DoorPort}/sync", UriKind.Absolute);
        using var way = new WebWay(door);
        await using (var stranger = await WebSocketDoor.KnockAsync(door, default))
        {
            await stranger.WriteAsync(RandomNumberGenerator.GetBytes(4096));
        }

        var accepting = offer.AcceptAsync(new Network.Agreeing(), default);
        phone.Vault = await LinkScan.JoinAsync((LinkCode.Parse(offer.Code)! with { Addresses = ["127.0.0.1"], Port = way.Port }).Print(), phone.Place, "Phone", new Network.Agreeing(), default);
        Assert.Equal("Phone", (await accepting).Name);
        await using var there = new SyncHub(phone.Vault, "1");
        await using (var stream = await WebSocketDoor.KnockAsync(door, default))
        {
            await there.SyncWithAsync(laptop.Vault.DeviceId, stream, null, default);
        }

        phone.Open = await phone.UnlockWith(phone.YubiKey);
        Assert.Equal("From the laptop", phone.Open.Databases.All.Single().Entries.Single().Title);
    }

    [Fact]
    public async Task A_link_code_works_once_and_a_device_out_of_reach_is_told_so()
    {
        using var laptop = await TestPerson.WithNewVault("Obelix");
        using var offer = new LinkOffer(laptop.Open);
        using var phone = TestPerson.WithoutVault(laptop.YubiKey);
        using var tablet = TestPerson.WithoutVault(laptop.YubiKey);
        using (var visitor = new TcpClient())
        {
            await visitor.ConnectAsync(IPAddress.Loopback, LinkCode.Parse(offer.Code)!.Port);
        }

        var accepting = offer.AcceptAsync(new Network.Agreeing(), default);
        phone.Vault = await LinkScan.JoinAsync(offer.Code, phone.Place, "Phone", new Network.Agreeing(), default);
        await accepting;

        await Assert.ThrowsAsync<TimeoutException>(() => LinkScan.JoinAsync(offer.Code, tablet.Place, "Tablet", new Network.Agreeing(), default));
    }

    [Fact]
    public void A_link_code_names_the_tunnel_as_one_more_address()
    {
        using var secret = SecretBytes.Random(32);
        var code = new LinkCode(["192.168.1.2", "10.0.0.7"], 47000, "ABC", secret, "wild-boar.trycloudflare.com");

        var read = LinkCode.Parse(code.Print())!;

        Assert.Equal(code.Addresses, read.Addresses);
        Assert.Equal("WILD-BOAR.TRYCLOUDFLARE.COM", read.Tunnel);
        Assert.Equal(5, code.Print().Split('/').Length);
        Assert.Empty(LinkCode.Parse((code with { Tunnel = string.Empty }).Print())!.Tunnel);
        Assert.Matches("^[0-9A-Z./+:-]+$", code.Print());
        Assert.Equal(read.Tunnel, LinkScan.WayTo(code.Print()).Tunnel);
    }

    [Theory]
    [InlineData("GET / HTTP/1.1\r\nHost: x\r\n\r\n", "HTTP/1.1 404")]
    [InlineData("GET /sync HTTP/1.1\r\nHost: x\r\n\r\n", "HTTP/1.1 404")]
    [InlineData("GET /sync HTTP/1.1\r\nSec-WebSocket-Key: dGhlIHNhbXBsZSBub25jZQ==\r\n\r\n", "Sec-WebSocket-Accept: s3pPLMBiTxaQ9kYGzzhZRbK+xOo=")]
    public async Task Only_visitors_that_know_the_way_get_past_the_door(string request, string answer)
    {
        using var laptop = await TestPerson.WithNewVault("Obelix");
        await using var hub = new SyncHub(laptop.Vault, "1");
        using var invitation = new SyncInvitation(hub, laptop.Vault);
        using var visitor = new TcpClient();
        await visitor.ConnectAsync(IPAddress.Loopback, invitation.Port);

        await visitor.GetStream().WriteAsync(Encoding.ASCII.GetBytes(request));
        var reply = new byte[1024];
        var length = await visitor.GetStream().ReadAsync(reply);

        Assert.Contains(answer, Encoding.ASCII.GetString(reply, 0, length), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_stranger_who_finds_the_address_gets_no_answer()
    {
        using var laptop = await TestPerson.WithNewVault("Obelix");
        await using var hub = new SyncHub(laptop.Vault, "1");
        using var invitation = new SyncInvitation(hub, laptop.Vault);
        await using var stream = await WebSocketDoor.KnockAsync(new Uri($"ws://127.0.0.1:{invitation.Port}/sync", UriKind.Absolute), default);

        await stream.WriteAsync(RandomNumberGenerator.GetBytes(4096));

        Assert.Equal(0, await stream.ReadAsync(new byte[1]).AsTask().WaitAsync(TimeSpan.FromSeconds(20)));
    }

    [Fact]
    public async Task In_the_same_network_the_code_leads_there_directly()
    {
        using var laptop = await TestPerson.WithNewVault("Obelix");
        laptop.Open.Databases.Create("Village");
        using var phone = await Network.AddDeviceAsync(laptop, "Phone");
        await using var here = new SyncHub(laptop.Vault, "1");
        await using var there = new SyncHub(phone.Vault, "1");
        here.Start();
        var code = new SyncCode(["192.0.2.1", "127.0.0.1", "nonsense"], here.Port, laptop.Vault.DeviceId, string.Empty);

        var result = await new SyncVisit(there, code).SyncAsync(default);

        Assert.Equal(laptop.Vault.Device.Name, result.DeviceName);
    }

    [Fact]
    public void The_code_survives_printing_and_scanning()
    {
        var code = new SyncCode(["192.168.1.2", "10.0.0.7"], 47474, "ABC", "wild-boar.trycloudflare.com");

        var read = SyncCode.Parse($" {code.Print()}\n")!;

        Assert.Equal(code.Print(), read.Print());
        Assert.Equal(code.Addresses, read.Addresses);
        Assert.Matches("^[0-9A-Z./+:-]+$", code.Print());
    }

    [Theory]
    [InlineData("HINKELSTEINSYNC1/10.0.0.7/47474/ABC/EVIL.EXAMPLE")]
    [InlineData("HINKELSTEINSYNC1/10.0.0.7/47474/ABC/API.TRYCLOUDFLARE.COM")]
    [InlineData("HINKELSTEINSYNC1/10.0.0.7/99999/ABC/")]
    [InlineData("HINKELSTEIN1/10.0.0.7/47474/ABC/")]
    [InlineData("https://example.com")]
    public void Other_codes_are_refused(string text) => Assert.Null(SyncCode.Parse(text));

    [Fact]
    public async Task Only_the_expected_tunnel_program_is_kept()
    {
        var folder = Directory.CreateTempSubdirectory("hinkelstein-tunnel").FullName;
        var content = "a program"u8.ToArray();
        using var http = new HttpClient(new Download(content));
        var address = new Uri("https://example.com/cloudflared", UriKind.Absolute);
        var right = new TunnelProgram(Path.Combine(folder, "right"), new TunnelRelease(address, Convert.ToHexString(SHA256.HashData(content)), content.Length));
        var wrong = new TunnelProgram(Path.Combine(folder, "wrong"), new TunnelRelease(address, new string('0', 64), content.Length));

        await right.FetchAsync(http, default);
        await Assert.ThrowsAsync<CryptographicException>(() => wrong.FetchAsync(http, default));

        Assert.True(await right.IsReadyAsync(default));
        Assert.Empty(Directory.GetFiles(Path.Combine(folder, "wrong")));
        await File.AppendAllTextAsync(right.File, "!");
        Assert.False(await right.IsReadyAsync(default));
        Directory.Delete(folder, recursive: true);
    }

    [Fact]
    public async Task Devices_sync_through_a_real_tunnel()
    {
        var program = Environment.GetEnvironmentVariable("HINKELSTEIN_CLOUDFLARED");
        Assert.SkipUnless(File.Exists(program), "Set HINKELSTEIN_CLOUDFLARED to the cloudflared program to go through the internet.");
        using var laptop = await TestPerson.WithNewVault("Obelix");
        laptop.Open.Databases.Create("Village");
        using var phone = await Network.AddDeviceAsync(laptop, "Phone");
        laptop.Open.Databases.All[0].Add(new EntryDraft { Title = "From the laptop" });
        await using var here = new SyncHub(laptop.Vault, "1");
        await using var there = new SyncHub(phone.Vault, "1");
        using var invitation = new SyncInvitation(here, laptop.Vault);
        var tool = new TunnelProgram(Path.GetDirectoryName(program)!, TunnelRelease.ForThisComputer!);
        Assert.True(await tool.IsReadyAsync(default));
        using var http = new HttpClient();
        await invitation.OpenTunnelAsync(tool, http, default);
        var visit = new SyncVisit(there, SyncCode.Parse(invitation.Code)! with { Addresses = [] });

        SyncResult? result = null;
        for (var attempt = 0; result is null && attempt < 20; attempt++)
        {
            try
            {
                result = await visit.SyncAsync(default);
            }
            catch (IOException)
            {
                await Task.Delay(TimeSpan.FromSeconds(2));
            }
        }

        phone.Open.Refresh();
        Assert.Equal("From the laptop", Assert.Single(phone.Open.Databases.All[0].Entries).Title);
        Assert.False((await visit.SyncAsync(default)).HasNews);
    }

    // Stands in for Cloudflare: whatever arrives here goes on inside a web connection.
    private sealed class WebWay : IDisposable
    {
        private readonly TcpListener listener = new(IPAddress.Loopback, 0);

        public WebWay(Uri door)
        {
            this.listener.Start();
            _ = this.PassOnAsync(door);
        }

        public int Port => ((IPEndPoint)this.listener.LocalEndpoint).Port;

        public void Dispose() => this.listener.Dispose();

        private async Task PassOnAsync(Uri door)
        {
            using var client = await this.listener.AcceptTcpClientAsync();
            await using var web = await WebSocketDoor.KnockAsync(door, default);
            await Task.WhenAny(client.GetStream().CopyToAsync(web), web.CopyToAsync(client.GetStream()));
        }
    }

    private sealed class Download(byte[] content) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(content) });
    }
}
