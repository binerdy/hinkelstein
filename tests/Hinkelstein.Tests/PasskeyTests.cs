using System.Buffers.Text;
using System.Formats.Cbor;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Hinkelstein.Core.Filling;
using Hinkelstein.Core.Passkeys;
using Hinkelstein.Core.Passwords;
using Hinkelstein.Core.Shell;
using Hinkelstein.Core.Vaults;
using Hinkelstein.Tests.Support;

namespace Hinkelstein.Tests;

public sealed class PasskeyTests
{
    private const string Page = "https://login.mail.example";
    private const string Challenge = "Y2hhbGxlbmdl";
    private const string Kram = "android:apk-key-hash:kram";

    [Fact]
    public async Task A_new_passkey_signs_in_as_a_website_expects_it()
    {
        using var obelix = await TestPerson.WithNewVault("Obelix");
        var database = obelix.Open.Databases.Create("Private");

        var created = JsonNode.Parse(Assert.Single((await Create(obelix.Open)).Values))!;
        var signedIn = JsonNode.Parse(Assert.Single((await SignIn(obelix.Open)).Values))!;

        var entry = Assert.Single(database.Entries);
        Assert.Equal(("Mail", "obelix", "https://mail.example"), (entry.Title, entry.UserName, entry.Website));
        Assert.Equal((string?)created["id"], (string?)signedIn["id"]);
        Assert.Equal("b2JlbGl4", Text(signedIn, "userHandle"));
        Assert.Equal(UseKind.Filled, Assert.Single(database.UsesOf(entry.Id)).Kind);

        using var publicKey = ReadCreated(created);
        var clientData = Bytes(signedIn, "clientDataJSON");
        var facts = Bytes(signedIn, "authenticatorData");
        Assert.Equal("""{"type":"webauthn.get","challenge":"Y2hhbGxlbmdl","origin":"https://login.mail.example","crossOrigin":false}""", Encoding.UTF8.GetString(clientData));
        Assert.Equal([.. SHA256.HashData("mail.example"u8), 0x1D, 0, 0, 0, 0], facts);
        Assert.True(publicKey.VerifyData((byte[])[.. facts, .. SHA256.HashData(clientData)], Bytes(signedIn, "signature"), HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence));
    }

    [Fact]
    public async Task A_passkey_joins_the_login_of_the_same_account_and_is_created_only_once()
    {
        using var obelix = await TestPerson.WithNewVault("Obelix");
        var database = obelix.Open.Databases.Create("Private");
        obelix.Open.Databases.Create("Village");
        var id = database.Add(new EntryDraft { Title = "Post", UserName = "obelix", Password = "pw", Website = "mail.example" });

        var created = await Create(obelix.Open);
        var again = await Create(obelix.Open, known: database.Find(id)!.Passkey!.Id);

        Assert.Equal(ShellProblem.None, created.Problem);
        Assert.Equal(ShellProblem.AlreadyThere, again.Problem);
        Assert.Equal(("Post", "pw"), (database.Find(id)!.Title, database.Find(id)!.Password));
        Assert.Single(database.Entries);
    }

    [Fact]
    public async Task The_user_chooses_the_database_and_the_account()
    {
        using var obelix = await TestPerson.WithNewVault("Obelix");
        obelix.Open.Databases.Create("Private");
        var village = obelix.Open.Databases.Create("Village");

        await Create(obelix.Open, "obelix", new Choices("Village", null));
        await Create(obelix.Open, "dogmatix", new Choices("Village", null));

        Assert.Equal(2, village.Entries.Count);
        Assert.Equal(ShellProblem.Refused, (await Create(obelix.Open, "idefix")).Problem);
        Assert.Equal(ShellProblem.Refused, (await SignIn(obelix.Open)).Problem);
        var answer = await SignIn(obelix.Open, choices: new Choices(null, "dogmatix"));
        Assert.Equal(village.Entries.Single(entry => entry.UserName == "dogmatix").Passkey!.Id, (string?)JsonNode.Parse(answer.Values[0])!["id"]);
        var asked = village.Entries.Single(entry => entry.UserName == "obelix").Passkey!.Id;
        Assert.Equal(asked, (string?)JsonNode.Parse((await SignIn(obelix.Open, known: asked)).Values[0])!["id"]);
        Assert.Equal(ShellProblem.NotFound, (await SignIn(obelix.Open, known: "c3RyYW5nZXI")).Problem);
    }

    [Theory]
    [InlineData("https://mail.example", "mail.example", true)]
    [InlineData("https://login.mail.example:8443", "mail.example", true)]
    [InlineData("https://mail.example", null, true)]
    [InlineData("http://localhost:5000", "localhost", true)]
    [InlineData("http://mail.example", "mail.example", false)]
    [InlineData("https://mail.example", "login.mail.example", false)]
    [InlineData("https://evilmail.example", "mail.example", false)]
    [InlineData("https://mail.example.evil.example", "mail.example", false)]
    [InlineData("https://mail.example", "example", false)]
    [InlineData("https://192.0.2.1", "192.0.2.1", false)]
    [InlineData("android:apk-key-hash:x", "mail.example", false)]
    public async Task A_page_gets_passkeys_only_for_its_own_site(string page, string? site, bool isAllowed)
    {
        using var obelix = await TestPerson.WithNewVault("Obelix");
        obelix.Open.Databases.Create("Private");

        var answer = await Ask(obelix.Open, new PasskeyRequest("test", page, IsNew: true, Wish(site, "obelix", null)));

        Assert.Equal(isAllowed ? ShellProblem.None : ShellProblem.Unreadable, answer.Problem);
        Assert.Equal(isAllowed ? 1 : 0, obelix.Open.Databases.All[0].Entries.Count);
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("""{"rp":{},"user":{"id":"eA","name":"x"}}""")]
    [InlineData("""{"challenge":"?","rp":{},"user":{"id":"eA","name":"x"}}""")]
    [InlineData("""{"challenge":5}""")]
    public async Task Nonsense_is_turned_down(string options)
    {
        using var obelix = await TestPerson.WithNewVault("Obelix");
        obelix.Open.Databases.Create("Private");

        Assert.Equal(ShellProblem.Unreadable, (await Ask(obelix.Open, new PasskeyRequest("test", Page, IsNew: true, options))).Problem);
        Assert.Equal(ShellProblem.Unreadable, (await Ask(obelix.Open, new PasskeyRequest("test", Page, IsNew: true, new string(' ', 60_000)))).Problem);
    }

    [Fact]
    public async Task A_website_without_a_common_algorithm_is_left_to_the_browser()
    {
        using var obelix = await TestPerson.WithNewVault("Obelix");
        obelix.Open.Databases.Create("Private");
        var wish = Wish("mail.example", "obelix", null).Replace("-7", "-257", StringComparison.Ordinal);

        Assert.Equal(ShellProblem.NotSupported, (await Ask(obelix.Open, new PasskeyRequest("test", Page, IsNew: true, wish))).Problem);
    }

    [Fact]
    public async Task An_app_gets_the_same_key_every_time_and_a_different_one_for_other_input()
    {
        using var obelix = await TestPerson.WithNewVault("Obelix");
        var database = obelix.Open.Databases.Create("Private");

        var created = Keys(await AskAsApp(obelix.Open, Kram, isNew: true, "notes"));
        var first = Keys(await AskAsApp(obelix.Open, Kram, isNew: false, "notes", "search"));
        var second = Keys(await AskAsApp(obelix.Open, Kram, isNew: false, "search"));

        Assert.True((bool?)created!["enabled"]);
        Assert.Equal((string?)created["results"]!["first"], (string?)first!["results"]!["first"]);
        Assert.Equal((string?)first["results"]!["second"], (string?)second!["results"]!["first"]);
        Assert.NotEqual((string?)first["results"]!["first"], (string?)first["results"]!["second"]);
        var secret = Base64Url.DecodeFromChars(database.Entries.Single().Passkey!.Secret);
        var salt = SHA256.HashData("WebAuthn PRF\0notes"u8);
        Assert.Equal(Base64Url.EncodeToString(HMACSHA256.HashData(secret, salt)), (string?)first["results"]!["first"]);
    }

    [Fact]
    public async Task Another_app_never_gets_the_key_even_if_it_names_the_same_website()
    {
        using var obelix = await TestPerson.WithNewVault("Obelix");
        obelix.Open.Databases.Create("Private");
        await AskAsApp(obelix.Open, Kram, isNew: true, "notes");

        var other = await AskAsApp(obelix.Open, "android:apk-key-hash:other", isNew: false, "notes");
        var fakePage = await PasskeyDesk.AnswerAsync(new PasskeyPage("https://evil.example"), isNew: false, KeyWish(isNew: false, "notes"), obelix.Open, new Choices(null, null));

        Assert.Equal(PasskeyProblem.None, other.Problem);
        Assert.Null(Keys(other));
        Assert.Equal(PasskeyProblem.NotAllowed, fakePage.Problem);
    }

    [Fact]
    public async Task A_passkey_made_without_a_key_gives_none_later()
    {
        using var obelix = await TestPerson.WithNewVault("Obelix");
        var database = obelix.Open.Databases.Create("Private");
        var created = await AskAsApp(obelix.Open, Kram, isNew: true);

        Assert.Null(Keys(created));
        Assert.Null(database.Entries.Single().Passkey!.Secret);
        Assert.Null(Keys(await AskAsApp(obelix.Open, Kram, isNew: false, "notes")));
    }

    [Theory]
    [InlineData("""{"prf":{"eval":{"first":"?"}}}""")]
    [InlineData("""{"prf":{"eval":{}}}""")]
    [InlineData("""{"prf":{"eval":{"first":"eA","second":"?"}}}""")]
    [InlineData("""{"prf":{"evalByCredential":{"eA":{"first":"?"}}}}""")]
    [InlineData("""{"prf":5}""")]
    public async Task Unreadable_input_for_a_key_is_turned_down(string extensions)
    {
        using var obelix = await TestPerson.WithNewVault("Obelix");
        obelix.Open.Databases.Create("Private");
        var wish = JsonNode.Parse(KeyWish(isNew: true))!;
        wish["extensions"] = JsonNode.Parse(extensions);

        var answer = await PasskeyDesk.AnswerAsync(new PasskeyPage(Kram), isNew: true, wish.ToJsonString(), obelix.Open, new Choices(null, null));

        Assert.Equal(PasskeyProblem.NotAllowed, answer.Problem);
    }

    [Fact]
    public async Task Programs_cannot_read_a_passkey()
    {
        using var obelix = await TestPerson.WithNewVault("Obelix");
        obelix.Open.Databases.Create("Private");
        await Create(obelix.Open);

        var answer = await ShellDesk.AnswerAsync(new SecretRequest("test", ["Private/Mail/passkey"]), obelix.Open, _ => Task.FromResult<FoundLogin?>(null), TimeProvider.System);

        Assert.Equal(ShellProblem.NotFound, answer.Problem);
    }

    [Fact]
    public async Task Saving_an_entry_does_not_damage_a_passkey_from_a_newer_version()
    {
        using var obelix = await TestPerson.WithNewVault("Obelix");
        var database = obelix.Open.Databases.Create("Private");
        var id = database.Add(new EntryDraft { Title = "Mail" });
        database.ResolveConflict(id, "passkey", """{"kind":"post-quantum"}""");

        database.Edit(id, database.Find(id)! with { Title = "Post" });

        Assert.Null(database.Find(id)!.Passkey);
        Assert.Equal("""{"kind":"post-quantum"}""", database.Records.Book.Find("entry", id)!["passkey"]);
    }

    private static Task<ShellAnswer> Create(OpenVault vault, string userName = "obelix", Choices? choices = null, string? known = null) =>
        Ask(vault, new PasskeyRequest("test", Page, IsNew: true, Wish("mail.example", userName, known)), choices);

    private static Task<ShellAnswer> SignIn(OpenVault vault, Choices? choices = null, string? known = null) =>
        Ask(vault, new PasskeyRequest("test", Page, IsNew: false, JsonSerializer.Serialize(new { challenge = Challenge, rpId = "mail.example", allowCredentials = List(known) })), choices);

    private static Task<ShellAnswer> Ask(OpenVault vault, PasskeyRequest request, Choices? choices = null) =>
        ShellDesk.AnswerAsync(request, vault, choices ?? new Choices(null, null));

    private static Task<PasskeyResult> AskAsApp(OpenVault vault, string app, bool isNew, params string[] inputs) =>
        PasskeyDesk.AnswerAsync(new PasskeyPage(app), isNew, KeyWish(isNew, inputs), vault, new Choices(null, null));

    private static string KeyWish(bool isNew, params string[] inputs)
    {
        var wish = JsonNode.Parse(isNew ? Wish("kram.example", "obelix", null) : $$"""{"challenge":"{{Challenge}}","rpId":"kram.example"}""")!;
        var printed = inputs.Select(input => Base64Url.EncodeToString(Encoding.UTF8.GetBytes(input))).ToList();
        if (printed.Count > 0)
        {
            wish["extensions"] = new JsonObject { ["prf"] = new JsonObject { ["eval"] = new JsonObject { ["first"] = printed[0], ["second"] = printed.ElementAtOrDefault(1) } } };
        }

        return wish.ToJsonString();
    }

    private static JsonNode? Keys(PasskeyResult result) => JsonNode.Parse(result.Answer)!["clientExtensionResults"]!["prf"];

    private static string Wish(string? site, string userName, string? known) => JsonSerializer.Serialize(new
    {
        challenge = Challenge,
        rp = new { id = site, name = "Mail" },
        user = new { id = Base64Url.EncodeToString(Encoding.UTF8.GetBytes(userName)), name = userName, displayName = userName },
        pubKeyCredParams = new[] { new { type = "public-key", alg = -7 } },
        excludeCredentials = List(known),
    });

    private static object[] List(string? known) => known is null ? [] : [new { type = "public-key", id = known }];

    private static string? Text(JsonNode answer, string name) => (string?)answer["response"]![name];

    private static byte[] Bytes(JsonNode answer, string name) => Base64Url.DecodeFromChars(Text(answer, name));

    private static ECDsa ReadCreated(JsonNode created)
    {
        var reader = new CborReader(Bytes(created, "attestationObject"), CborConformanceMode.Ctap2Canonical);
        Assert.Equal(3, reader.ReadStartMap());
        Assert.Equal(("fmt", "none", "attStmt"), (reader.ReadTextString(), reader.ReadTextString(), reader.ReadTextString()));
        reader.SkipValue();
        Assert.Equal("authData", reader.ReadTextString());
        var facts = reader.ReadByteString();
        Assert.Equal(Bytes(created, "authenticatorData"), facts);
        Assert.Equal(0x5D, facts[32]);
        Assert.Equal((string?)created["id"], Base64Url.EncodeToString(facts.AsSpan(55, 32)));

        var key = new CborReader(facts.AsMemory(87), CborConformanceMode.Ctap2Canonical);
        Assert.Equal(5, key.ReadStartMap());
        Assert.Equal([1, 2, 3, -7, -1, 1], Enumerable.Range(0, 6).Select(_ => key.ReadInt32()));
        Assert.Equal(-2, key.ReadInt32());
        var x = key.ReadByteString();
        Assert.Equal(-3, key.ReadInt32());
        var curve = ECDsa.Create(new ECParameters { Curve = ECCurve.NamedCurves.nistP256, Q = new ECPoint { X = x, Y = key.ReadByteString() } });
        Assert.Equal(curve.ExportSubjectPublicKeyInfo(), Bytes(created, "publicKey"));
        return curve;
    }

    private sealed class Choices(string? database, string? userName) : IPasskeyQuestions
    {
        public Task<FoundLogin?> ChooseLoginAsync(IReadOnlyList<FoundLogin> logins) => Task.FromResult(logins.FirstOrDefault(login => login.Entry.UserName == userName));

        public Task<Database?> ChooseDatabaseAsync(IReadOnlyList<Database> databases) => Task.FromResult(databases.FirstOrDefault(candidate => candidate.Name == database));
    }
}
