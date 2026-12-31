using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Hinkelstein.Core.Filling;
using Hinkelstein.Core.Passwords;
using Hinkelstein.Core.Vaults;

namespace Hinkelstein.Core.Passkeys;

// Creates passkeys and signs in with them. The caller has obtained the user's consent and YubiKey before the vault gets here.
public static class PasskeyDesk
{
    // What a website says about the new account, to be shown before the YubiKey. Null if the wish cannot be read.
    public static string? AccountIn(string options) => Read(options, PasskeysJson.Default.CreationWish)?.User?.Name;

    // For an app, which has no address of its own that says anything.
    public static string? SiteIn(PasskeyPage page, bool isNew, string options) =>
        page.SiteFor(isNew ? Read(options, PasskeysJson.Default.CreationWish)?.Rp?.Id : Read(options, PasskeysJson.Default.SignInWish)?.RpId);

    public static Task<PasskeyResult> AnswerAsync(PasskeyPage page, bool isNew, string options, OpenVault vault, IPasskeyQuestions questions) =>
        isNew ? CreateAsync(page, options, vault, questions) : SignInAsync(page, options, vault, questions);

    private static async Task<PasskeyResult> CreateAsync(PasskeyPage page, string options, OpenVault vault, IPasskeyQuestions questions)
    {
        var wish = Read(options, PasskeysJson.Default.CreationWish);
        if (wish is not { Challenge: { } challenge, User: { Id: { } user, Name: { } userName } } || page.SiteFor(wish.Rp?.Id) is not { } site || !IsEncoded(challenge) || !IsEncoded(user) || wish.Extensions?.IsReadable == false)
        {
            return new PasskeyResult(PasskeyProblem.NotAllowed);
        }

        if (wish.PubKeyCredParams is { Count: > 0 } kinds && kinds.All(kind => kind.Alg != PasskeySigner.Es256))
        {
            return new PasskeyResult(PasskeyProblem.NotSupported);
        }

        if (Find(vault, site, wish.ExcludeCredentials ?? []).Count > 0)
        {
            return new PasskeyResult(PasskeyProblem.AlreadyThere);
        }

        var known = FindLogin(vault, site, userName);
        var database = known?.Database ?? await ChooseDatabaseAsync(vault, questions).ConfigureAwait(false);
        if (database is null)
        {
            return new PasskeyResult(PasskeyProblem.Refused);
        }

        var (passkey, answer) = PasskeySigner.Create(page, site, challenge, user, userName, wish.Extensions);
        if (known is not null)
        {
            database.Edit(known.Entry.Id, known.Entry with { Passkey = passkey });
        }
        else
        {
            var title = wish.Rp?.Name is { Length: > 0 } name ? name : site;
            database.Add(new EntryDraft { Title = title, UserName = userName, Website = $"https://{site}", Passkey = passkey });
        }

        return new PasskeyResult(PasskeyProblem.None, answer);
    }

    private static async Task<PasskeyResult> SignInAsync(PasskeyPage page, string options, OpenVault vault, IPasskeyQuestions questions)
    {
        var wish = Read(options, PasskeysJson.Default.SignInWish);
        if (wish?.Challenge is not { } challenge || page.SiteFor(wish.RpId) is not { } site || !IsEncoded(challenge) || wish.Extensions?.IsReadable == false)
        {
            return new PasskeyResult(PasskeyProblem.NotAllowed);
        }

        var found = Find(vault, site, wish.AllowCredentials ?? [], isAnyWithoutList: true);
        if (found.Count == 0)
        {
            return new PasskeyResult(PasskeyProblem.NotFound);
        }

        var login = found.Count == 1 ? found[0] : await questions.ChooseLoginAsync(found).ConfigureAwait(false);
        if (login?.Entry.Passkey is not { } passkey)
        {
            return new PasskeyResult(PasskeyProblem.Refused);
        }

        try
        {
            var answer = PasskeySigner.SignIn(page, passkey, challenge, wish.Extensions);
            login.Database.NoteUse(login.Entry.Id, UseKind.Filled);
            return new PasskeyResult(PasskeyProblem.None, answer);
        }
        catch (CryptographicException)
        {
            return new PasskeyResult(PasskeyProblem.NotFound);
        }
    }

    private static IReadOnlyList<FoundLogin> Find(OpenVault vault, string site, IReadOnlyList<KnownPasskey> list, bool isAnyWithoutList = false) =>
        [.. LoginFinder.All(vault).Where(login =>
            login.Entry.Passkey is { } passkey
            && passkey.Site == site
            && ((isAnyWithoutList && list.Count == 0) || list.Any(known => known.Id == passkey.Id)))];

    // The login with the password of the same account gets the passkey too, but never loses one it has.
    private static FoundLogin? FindLogin(OpenVault vault, string site, string userName) =>
        LoginFinder.For($"https://{site}", vault).FirstOrDefault(login =>
            login.Database.CanWrite && login.Entry.Passkey is null && login.Entry.UserName.Equals(userName, StringComparison.OrdinalIgnoreCase));

    private static async Task<Database?> ChooseDatabaseAsync(OpenVault vault, IPasskeyQuestions questions)
    {
        Database[] databases = [.. vault.Databases.All.Where(database => database.CanWrite)];
        return databases is [var only] ? only : await questions.ChooseDatabaseAsync(databases).ConfigureAwait(false);
    }

    private static bool IsEncoded(string text) => text.Length > 0 && Base64Url.IsValid(text);

    private static T? Read<T>(string options, JsonTypeInfo<T> type)
        where T : class
    {
        try
        {
            return JsonSerializer.Deserialize(options, type);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
