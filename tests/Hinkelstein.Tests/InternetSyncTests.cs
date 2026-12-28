using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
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

    private sealed class Download(byte[] content) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(content) });
    }
}
