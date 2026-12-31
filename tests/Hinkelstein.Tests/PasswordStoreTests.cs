using System.Text;
using Hinkelstein.Core.Foundation.Programs;
using Hinkelstein.Core.Importing;
using Hinkelstein.Core.Passwords;
using Hinkelstein.Tests.Support;

namespace Hinkelstein.Tests;

public sealed class PasswordStoreTests : IDisposable
{
    private readonly string store = Directory.CreateTempSubdirectory("hinkelstein-pass").FullName;

    [Fact]
    public async Task A_store_shows_its_entries_and_decrypts_only_the_chosen_ones()
    {
        await using var me = await TestGnuPG.CreateAsync();
        await me.WriteStoreAsync(this.store, new Dictionary<string, string>
        {
            ["mail.example"] = "wild-böar-4711\nusername: obelix\nurl: https://mail.example\n",
            ["Village/Gate/wifi"] = "granite",
        });
        await File.WriteAllTextAsync(Path.Combine(this.store, ".gpg-id"), "obelix", TestContext.Current.CancellationToken);
        Directory.CreateDirectory(Path.Combine(this.store, ".git", "objects"));
        await File.WriteAllTextAsync(Path.Combine(this.store, ".git", "objects", "old.gpg"), "x", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(Path.Combine(this.store, "broken.gpg"), "rubbish", TestContext.Current.CancellationToken);

        var candidates = PasswordStore.Open(this.store, me.Gpg).ToDictionary(candidate => candidate.Title);

        Assert.Equal(["broken", "mail.example", "wifi"], candidates.Keys.Order());
        Assert.Equal("Village / Gate", candidates["wifi"].Group);
        var mail = await ReadAsync(candidates["mail.example"]);
        Assert.Equal(("wild-böar-4711", "obelix", "https://mail.example", string.Empty), (mail!.Draft.Password, mail.Draft.UserName, mail.Draft.Website, mail.Draft.Notes));
        Assert.Equal(("granite", "Village / Gate"), ((await ReadAsync(candidates["wifi"]))!.Draft.Password, candidates["wifi"].Group));
        Assert.Null(await ReadAsync(candidates["broken"]));
    }

    [Fact]
    public async Task What_is_encrypted_for_somebody_else_does_not_stop_the_import()
    {
        await using var me = await TestGnuPG.CreateAsync();
        await using var asterix = await TestGnuPG.CreateAsync();
        await me.WriteStoreAsync(this.store, new Dictionary<string, string> { ["mine"] = "granite" });
        await asterix.WriteStoreAsync(this.store, new Dictionary<string, string> { ["theirs"] = "potion" });

        var candidates = PasswordStore.Open(this.store, me.Gpg);

        Assert.Equal(["granite", null], await Task.WhenAll(candidates.Select(async candidate => (await ReadAsync(candidate))?.Draft.Password)));
    }

    [Theory]
    [InlineData("[GNUPG:] NO_SECKEY 489F109CF1E74FE2\n[GNUPG:] ERROR pkdecrypt_failed 33554449\n", false)]
    [InlineData("[GNUPG:] NODATA 1\n", false)]
    [InlineData("[GNUPG:] ERROR pkdecrypt_failed 83886179\n", true)]
    [InlineData("[GNUPG:] ERROR pkdecrypt_failed 33554449\n[GNUPG:] ERROR pkdecrypt_failed 67108875\n", true)]
    public void A_cancelled_or_wrong_passphrase_is_told_apart_from_a_missing_key(string status, bool isRefused) =>
        Assert.Equal(isRefused, GnuPG.IsRefused(status));

    [Fact]
    public void Texts_below_the_password_are_kept()
    {
        var entry = Read("pw: x\r\nLogin: obelix\r\nPIN: 4711\r\n---\r\nuser: other\r\nurl: https://a.example\r\notpauth://totp/x?secret=ABC\r\n");

        Assert.Equal(("pw: x", "obelix", "https://a.example", "PIN: 4711\nuser: other"), (entry.Draft.Password, entry.Draft.UserName, entry.Draft.Website, entry.Draft.Notes));
        Assert.Equal(SkipReason.OneTimeCode, Assert.Single(entry.LeftOut));
    }

    [Fact]
    public void Only_a_one_time_code_is_not_mistaken_for_a_password()
    {
        var entry = Read("otpauth://totp/x?secret=ABC\n");

        Assert.Equal((string.Empty, string.Empty), (entry.Draft.Password, entry.Draft.Notes));
        Assert.Single(entry.LeftOut);
    }

    [Fact]
    public void Entries_of_old_gopass_versions_have_their_password_further_down()
    {
        var entry = Read("GOPASS-SECRET-1.0\nUser: obelix\nPassword: granite\n\nfree text\n");

        Assert.Equal(("obelix", "granite", "free text"), (entry.Draft.UserName, entry.Draft.Password, entry.Draft.Notes));
    }

    [Fact]
    public void Keys_and_files_are_kept_whole()
    {
        const string Key = "-----BEGIN PRIVATE KEY-----\nabc\n-----END PRIVATE KEY-----";
        byte[] picture = [0x89, 0x50, 0x4E, 0x47, 0xFF, 0x00];

        var key = Read(Key + "\n");
        var file = PasswordStoreEntry.Read("picture.png", string.Empty, picture);

        Assert.Equal((EntryKind.Note, Key, string.Empty), (key.Draft.Kind, key.Draft.Notes, key.Draft.Password));
        Assert.Equal(EntryKind.Note, file.Draft.Kind);
        Assert.Equal("picture.png", Assert.Single(file.Files).Name);
        Assert.Equal(picture, file.Files[0].Content.ToArray());
    }

    [Theory]
    [InlineData("notes.txt", ImportProblem.NoPasswordStore)]
    [InlineData("mail.age", ImportProblem.AgePasswordStore)]
    public void Other_folders_say_why_they_cannot_be_read(string file, ImportProblem problem)
    {
        File.WriteAllText(Path.Combine(this.store, file), "x");

        Assert.Equal(problem, Assert.Throws<ImportException>(() => PasswordStore.Open(this.store, new GnuPG("gpg"))).Problem);
    }

    public void Dispose() => Directory.Delete(this.store, recursive: true);

    private static ImportedEntry Read(string text) => PasswordStoreEntry.Read("Mail", string.Empty, Encoding.UTF8.GetBytes(text));

    private static Task<ImportedEntry?> ReadAsync(ImportCandidate candidate) => candidate.ReadAsync(TestContext.Current.CancellationToken);
}
