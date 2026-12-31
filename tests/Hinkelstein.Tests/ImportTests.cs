using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Hinkelstein.Core.Importing;
using Hinkelstein.Core.Passwords;

namespace Hinkelstein.Tests;

public sealed class ImportTests
{
    [Theory]
    [InlineData("keepass-3-aes.kdbx")]
    [InlineData("keepass-4-argon2-aes.kdbx")]
    [InlineData("keepass-4-argon2-chacha20.kdbx")]
    public async Task A_KeePass_file_is_read_completely(string name)
    {
        var file = await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));
        Assert.True(Importer.NeedsPassword(file));

        var result = Importer.Read(file, "test-password", CancellationToken.None);

        Assert.Equal(["Mail", "Wifi"], result.Entries.Select(entry => entry.Draft.Title));
        var mail = result.Entries[0].Draft;
        Assert.Equal(("obelix", "wild-böar-4711", "https://mail.example", string.Empty), (mail.UserName, mail.Password, mail.Website, mail.Group));
        var wifi = result.Entries[1];
        Assert.Equal(("magic&potion<1>", "PIN: 4711", "Village"), (wifi.Draft.Password, wifi.Draft.Notes, wifi.Draft.Group));
        Assert.Equal("granite", Encoding.UTF8.GetString(Assert.Single(wifi.Files).Content.Span));
        Assert.Equal(SkipReason.OneTimeCode, Assert.Single(wifi.LeftOut));
        Assert.Empty(result.Unsupported);
        Assert.Equal(ImportProblem.WrongPassword, Assert.Throws<ImportException>(() => Importer.Read(file, "wrong", CancellationToken.None)).Problem);
    }

    [Fact]
    public void Browser_exports_are_understood_including_quotes_and_line_breaks()
    {
        const string Chrome = "name,url,username,password,note\r\nMail,https://mail.example/login,obelix,\"a,\"\"b\"\"\nc\",\"two\r\nlines\"\r\n,https://www.wifi.example,asterix,plain,\r\n";

        var entries = Read(Chrome).Entries.Select(entry => entry.Draft).ToList();

        Assert.Equal(2, entries.Count);
        Assert.Equal(("Mail", "a,\"b\"\nc", "two\r\nlines"), (entries[0].Title, entries[0].Password, entries[0].Notes));
        Assert.Equal(("www.wifi.example", "plain"), (entries[1].Title, entries[1].Password));
        Assert.Equal("x", Read("\"url\",\"username\",\"password\"\n\"https://a.example\",\"u\",\"x\"").Entries[0].Draft.Password);
    }

    [Fact]
    public void Bitwarden_exports_are_understood_and_what_is_missing_is_listed()
    {
        const string Json = """
            {"encrypted":false,"folders":[{"id":"f1","name":"Village"}],"items":[
              {"type":1,"name":"Mail","folderId":"f1","notes":null,"fields":[{"name":"PIN","value":"4711"}],
               "login":{"username":"obelix","password":"pw","totp":"ABC","uris":[{"uri":"https://mail.example"}],"fido2Credentials":[{"credentialId":"x"}]}},
              {"type":2,"name":"Recipe","notes":"potion","folderId":null},
              {"type":3,"name":"Card"}]}
            """;

        var result = Read(Json);

        var mail = result.Entries[0].Draft;
        Assert.Equal(("Village", "obelix", "pw", "https://mail.example", "PIN: 4711"), (mail.Group, mail.UserName, mail.Password, mail.Website, mail.Notes));
        Assert.Equal((EntryKind.Note, "potion"), (result.Entries[1].Draft.Kind, result.Entries[1].Draft.Notes));
        Assert.Equal([SkipReason.OneTimeCode, SkipReason.Passkey], result.Entries[0].LeftOut);
        Assert.Equal(new SkippedItem("Card", SkipReason.UnknownKind), Assert.Single(result.Unsupported));
    }

    [Theory]
    [InlineData("4a5e1e4b-aab8-4bf3-8f1d-0c2f6a1b9d10", "0", "Sl4eS6q4S_OPHQwvahudEA")]
    [InlineData("b64.AQID", "0", "AQID")]
    [InlineData("b64.AQID", "7", null)]
    [InlineData("x", "0", null)]
    public void Passkeys_come_along_from_Bitwarden_if_websites_will_accept_them(string id, string counter, string? expected)
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var json = JsonSerializer.Serialize(new
        {
            items = new[]
            {
                new
                {
                    type = 1,
                    name = "Mail",
                    login = new { fido2Credentials = new[] { new { credentialId = id, keyValue = Base64Url.EncodeToString(key.ExportPkcs8PrivateKey()), rpId = "mail.example", userHandle = "eA", userName = "obelix", counter } } },
                },
            },
        });

        var result = Read(json);

        Assert.Equal(expected, result.Entries[0].Draft.Passkey?.Id);
        Assert.Equal(expected is null ? 1 : 0, result.Entries[0].LeftOut.Count);
    }

    [Theory]
    [InlineData("hello", ImportProblem.UnknownFormat)]
    [InlineData("{\"encrypted\":true}", ImportProblem.Encrypted)]
    [InlineData("{broken", ImportProblem.UnknownFormat)]
    [InlineData("", ImportProblem.UnknownFormat)]
    public void Unusable_files_say_why(string content, ImportProblem problem) =>
        Assert.Equal(problem, Assert.Throws<ImportException>(() => Read(content)).Problem);

    [Fact]
    public async Task A_hostile_KeePass_file_cannot_keep_the_computer_busy()
    {
        var file = await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, "Fixtures", "keepass-3-aes.kdbx"), TestContext.Current.CancellationToken);
        byte[] rounds = [6, 8, 0];
        file.AsSpan(file.AsSpan().IndexOf(rounds) + rounds.Length, 8).Fill(0x7F);

        var problem = Assert.Throws<ImportException>(() => Importer.Read(file, "test-password", CancellationToken.None));

        Assert.Contains("too long", problem.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("url,username,password\n\"open")]
    [InlineData("url,username,password\na,b,\"")]
    [InlineData("{\"items\":[{\"type\":1,\"login\":7}]}")]
    [InlineData("{\"items\":{\"a\":1}}")]
    [InlineData("{\"items\":[1,null]}")]
    public void Broken_files_never_crash_the_app(string content)
    {
        var problem = Record.Exception(() => Read(content));

        Assert.True(problem is null or ImportException, problem?.ToString());
    }

    [Fact]
    public void A_large_export_is_read_quickly()
    {
        var rows = string.Concat(Enumerable.Repeat("https://a.example,obelix,\"p,\"\"w\"\"\"\n", 100_000));

        Assert.Equal(100_000, Read($"url,username,password\n{rows}").Entries.Count);
    }

    private static ImportResult Read(string content) => Importer.Read(Encoding.UTF8.GetBytes(content), string.Empty, CancellationToken.None);
}
