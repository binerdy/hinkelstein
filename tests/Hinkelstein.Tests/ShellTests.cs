using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Hinkelstein.Core.Filling;
using Hinkelstein.Core.Passwords;
using Hinkelstein.Core.Shell;
using Hinkelstein.Core.Shell.Tokens;
using Hinkelstein.Core.Vaults;
using Hinkelstein.Tests.Support;

namespace Hinkelstein.Tests;

public sealed class ShellTests
{
    [Fact]
    public async Task A_program_gets_exactly_what_it_named_and_the_log_shows_it()
    {
        using var obelix = await TestPerson.WithNewVault("Obelix");
        var dev = obelix.Open.Databases.Create("dev");
        var api = dev.Add(new EntryDraft { Title = "api/v2", UserName = "menhir", Password = "s3cret" });

        var answer = await Ask(obelix.Open, new SecretRequest("test", ["dev/api/v2", "DEV/API/V2/username"]));

        Assert.Equal(["s3cret", "menhir"], answer.Values);
        Assert.All(dev.UsesOf(api), use => Assert.Equal(UseKind.GivenToProgram, use.Kind));
        Assert.Equal(ShellProblem.NotFound, (await Ask(obelix.Open, new SecretRequest("test", ["dev/api/v2", "dev/other"]))).Problem);
    }

    [Fact]
    public async Task An_API_key_goes_to_scripts_but_never_into_a_website()
    {
        using var obelix = await TestPerson.WithNewVault("Obelix");
        obelix.Open.Databases.Create("dev").Add(new EntryDraft { Kind = EntryKind.ApiKey, Title = "menhir", Password = "sk-4711", Website = "https://village.example/v1" });

        Assert.Equal(["sk-4711", "https://village.example/v1"], (await Ask(obelix.Open, new SecretRequest("test", ["dev/menhir", "dev/menhir/website"]))).Values);
        Assert.Empty(LoginFinder.For("https://village.example/v1", obelix.Open));
    }

    [Fact]
    public async Task Two_entries_with_the_same_name_are_never_guessed()
    {
        using var obelix = await TestPerson.WithNewVault("Obelix");
        var dev = obelix.Open.Databases.Create("dev");
        dev.Add(new EntryDraft { Title = "api", Password = "one" });
        dev.Add(new EntryDraft { Title = "api", Password = "two" });

        Assert.Equal(ShellProblem.Ambiguous, (await Ask(obelix.Open, new SecretRequest("test", ["dev/api"]))).Problem);
    }

    [Theory]
    [InlineData(KeyPairKind.Rsa4096, "PS256")]
    [InlineData(KeyPairKind.P256, null)]
    public async Task A_use_only_key_signs_tokens_but_is_never_handed_out(KeyPairKind kind, string? algorithm)
    {
        using var obelix = await TestPerson.WithNewVault("Obelix");
        var pair = KeyPair.Create(kind);
        obelix.Open.Databases.Create("dev").Add(new EntryDraft { Kind = EntryKind.KeyPair, Title = "signer", PrivateKey = pair.PrivateKey, UseOnly = true });

        var content = new TokenContent { Issuer = "gaul", Audience = "rome", Algorithm = algorithm, Claims = """{"scope":"read"}""" };
        var token = Assert.Single((await Ask(obelix.Open, new TokenRequest("test", "dev/signer", content))).Values);

        var parts = token.Split('.');
        Assert.True(IsSignedBy(pair.PublicKey, kind, Encoding.ASCII.GetBytes($"{parts[0]}.{parts[1]}"), Base64Url.DecodeFromChars(parts[2])));
        using var claims = JsonDocument.Parse(Base64Url.DecodeFromChars(parts[1]));
        Assert.Equal(("gaul", "read"), (claims.RootElement.GetProperty("iss").GetString(), claims.RootElement.GetProperty("scope").GetString()));
        Assert.Equal(300, claims.RootElement.GetProperty("exp").GetInt64() - claims.RootElement.GetProperty("iat").GetInt64());
        Assert.Equal(ShellProblem.UseOnly, (await Ask(obelix.Open, new SecretRequest("test", ["dev/signer"]))).Problem);
        Assert.Equal(ShellProblem.UseOnly, (await Ask(obelix.Open, new SecretRequest("test", ["dev/signer/Private-Key"]))).Problem);
    }

    [Theory]
    [InlineData("mail.example", "https://mail.example/login", true)]
    [InlineData("https://www.mail.example/", "https://accounts.mail.example", true)]
    [InlineData("other.example mail.example", "https://mail.example", true)]
    [InlineData("mail.example", "http://mail.example", false)]
    [InlineData("mail.example", "https://mail.example.evil.example", false)]
    [InlineData("mail.example", "https://evilmail.example", false)]
    [InlineData("mail.example", "https://mail.example@evil.example/", false)]
    [InlineData("accounts.mail.example", "https://mail.example", false)]
    [InlineData("mail.example", "https://mail.example:8443", false)]
    [InlineData("http://localhost:5000", "http://localhost:5000/login", true)]
    [InlineData("example", "https://mail.example", false)]
    [InlineData("android://real@com.mail", "android://real@com.mail", true)]
    [InlineData("android://real@com.mail", "android://real@com.mail.evil", false)]
    [InlineData("android://real@com.mail", "android://fake@com.mail", false)]
    [InlineData("android://com.mail", "android://fake@com.mail", false)]
    [InlineData("com.mail", "android://real@com.mail", false)]
    [InlineData("", "https://mail.example", false)]
    public void Passwords_only_go_where_they_belong(string saved, string page, bool expected) =>
        Assert.Equal(expected, WebAddress.Matches(saved, page));

    [Theory]
    [InlineData("https://mail.example android://real@com.mail", "android://fake@com.mail", true)]
    [InlineData("android://real@com.mail", "android://real@com.mail", false)]
    [InlineData("android://real@com.mail", "android://other@com.chat", false)]
    [InlineData("com.mail", "https://com.mail", false)]
    public void An_app_that_borrows_a_name_is_noticed(string saved, string page, bool expected) =>
        Assert.Equal(expected, WebAddress.IsImpostor(saved, page));

    [Fact]
    public void Fingerprints_are_not_shown() =>
        Assert.Equal("mail.example android://com.mail", WebAddress.Shorten("mail.example android://real@com.mail"));

    [Fact]
    public async Task Requests_too_long_to_read_are_turned_down()
    {
        using var obelix = await TestPerson.WithNewVault("Obelix");

        Assert.Equal(ShellProblem.Unreadable, (await Ask(obelix.Open, new SecretRequest("test", [.. Enumerable.Repeat("dev/api", 11)]))).Problem);
        Assert.Equal(ShellProblem.Unreadable, (await Ask(obelix.Open, new TokenRequest("test", "dev/signer", new TokenContent { Claims = new string(' ', 1001) }))).Problem);
    }

    [Fact]
    public async Task A_website_gets_one_login_that_the_user_chose()
    {
        using var obelix = await TestPerson.WithNewVault("Obelix");
        var database = obelix.Open.Databases.Create("Private");
        database.Add(new EntryDraft { Title = "Mine", UserName = "obelix", Password = "one", Website = "mail.example" });
        database.Add(new EntryDraft { Title = "Dog", UserName = "dogmatix", Password = "two", Website = "mail.example" });

        var answer = await ShellDesk.AnswerAsync(
            new WebsiteRequest("test", "https://mail.example"),
            obelix.Open,
            logins => Task.FromResult<FoundLogin?>(logins.Single(login => login.Entry.Title == "Dog")),
            TimeProvider.System);

        Assert.Equal(["dogmatix", "two"], answer.Values);
        Assert.Equal(ShellProblem.NotFound, (await Ask(obelix.Open, new WebsiteRequest("test", "https://evil.example"))).Problem);
    }

    [Fact]
    public async Task Every_request_needs_its_own_touch_even_while_the_vault_is_open()
    {
        using var obelix = await TestPerson.WithNewVault("Obelix");
        obelix.Open.Databases.Create("dev").Add(new EntryDraft { Title = "api", Password = "s3cret" });
        using var door = new VaultDoor(obelix.Vault, obelix.YubiKey);
        door.Enter(obelix.Open);
        var name = $"hink-{Guid.NewGuid():N}";
        await using var hub = new ShellHub((request, cancellation) => door.UseOnceAsync(vault => Ask(vault, request), cancellation), name);
        hub.Start();
        var touches = obelix.YubiKey.Touches;

        var first = await ShellClient.AskAsync(new SecretRequest("test", ["dev/api"]), TestContext.Current.CancellationToken, name);
        await ShellClient.AskAsync(new SecretRequest("test", ["dev/api"]), TestContext.Current.CancellationToken, name);
        var refused = await Assert.ThrowsAsync<ShellException>(() => ShellClient.AskAsync(new SecretRequest("test", ["dev/no"]), TestContext.Current.CancellationToken, name));

        Assert.Equal("s3cret", Assert.Single(first));
        Assert.Equal(3, obelix.YubiKey.Touches - touches);
        Assert.Equal(ShellProblem.NotFound, refused.Problem);
        Assert.Equal(2, door.Open!.Databases.All[0].UsesOf(door.Open.Databases.All[0].Entries[0].Id).Count);
    }

    private static Task<ShellAnswer> Ask(OpenVault vault, ShellRequest request) =>
        ShellDesk.AnswerAsync(request, vault, _ => Task.FromResult<FoundLogin?>(null), TimeProvider.System);

    private static bool IsSignedBy(string publicKey, KeyPairKind kind, byte[] message, byte[] signature)
    {
        if (kind == KeyPairKind.P256)
        {
            using var curve = ECDsa.Create();
            curve.ImportFromPem(publicKey);
            return curve.VerifyData(message, signature, HashAlgorithmName.SHA256);
        }

        using var rsa = RSA.Create();
        rsa.ImportFromPem(publicKey);
        return rsa.VerifyData(message, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pss);
    }
}
