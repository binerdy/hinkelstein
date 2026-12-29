using System.Security.Cryptography;
using Hinkelstein.Core.Filling;
using Hinkelstein.Core.Foundation.Cryptography;
using Hinkelstein.Core.Passkeys;
using Hinkelstein.Core.Passwords;
using Hinkelstein.Core.Shell.Tokens;
using Hinkelstein.Core.Vaults;

namespace Hinkelstein.Core.Shell;

// Answers what programs ask for. The caller has obtained the user's consent and YubiKey before the vault gets here.
public static class ShellDesk
{
    public static async Task<ShellAnswer> AnswerAsync(
        ShellRequest request, OpenVault vault, Func<IReadOnlyList<FoundLogin>, Task<FoundLogin?>> choose, TimeProvider time)
    {
        if (!RequestLimits.Allow(request))
        {
            return ShellAnswer.Failed(ShellProblem.Unreadable);
        }

        try
        {
            return request switch
            {
                SecretRequest secrets => HandOver(secrets, vault),
                TokenRequest token => Sign(token, vault, time),
                WebsiteRequest website => await FillAsync(website, vault, choose).ConfigureAwait(false),
                _ => ShellAnswer.Failed(ShellProblem.Unreadable),
            };
        }
        catch (ShellException exception)
        {
            return ShellAnswer.Failed(exception.Problem, exception.Detail);
        }
        catch (CryptographicException exception)
        {
            return ShellAnswer.Failed(ShellProblem.NotAKey, exception.Message);
        }
    }

    public static async Task<ShellAnswer> AnswerAsync(PasskeyRequest request, OpenVault vault, IPasskeyQuestions questions)
    {
        // Only the phone knows for sure which app is asking.
        var page = new PasskeyPage(request.Page);
        if (!page.IsWebsite || !RequestLimits.Allow(request))
        {
            return ShellAnswer.Failed(ShellProblem.Unreadable);
        }

        var result = request.IsNew
            ? await PasskeyDesk.CreateAsync(page, request.Options, vault, questions).ConfigureAwait(false)
            : await PasskeyDesk.SignInAsync(page, request.Options, vault, questions).ConfigureAwait(false);
        return result.Problem switch
        {
            PasskeyProblem.None => ShellAnswer.Of(result.Answer),
            PasskeyProblem.Refused => ShellAnswer.Failed(ShellProblem.Refused),
            PasskeyProblem.NotFound => ShellAnswer.Failed(ShellProblem.NotFound, page.Host),
            PasskeyProblem.AlreadyThere => ShellAnswer.Failed(ShellProblem.AlreadyThere, page.Host),
            PasskeyProblem.NotSupported => ShellAnswer.Failed(ShellProblem.NotSupported),
            _ => ShellAnswer.Failed(ShellProblem.Unreadable),
        };
    }

    private static ShellAnswer HandOver(SecretRequest request, OpenVault vault)
    {
        var secrets = request.References.Select(reference => SecretReference.Read(reference, vault)).ToList();
        foreach (var (database, entry, _) in secrets)
        {
            database.NoteUse(entry.Id, UseKind.GivenToProgram);
        }

        return ShellAnswer.Of([.. secrets.Select(secret => secret.Value)]);
    }

    private static ShellAnswer Sign(TokenRequest request, OpenVault vault, TimeProvider time)
    {
        var (database, entry) = SecretReference.Find(request.Reference, vault);
        var token = TokenSigner.Sign(PrivateKey.Read(entry.PrivateKey), request.Content, time);
        database.NoteUse(entry.Id, UseKind.UsedToSign);
        return ShellAnswer.Of(token);
    }

    private static async Task<ShellAnswer> FillAsync(
        WebsiteRequest request, OpenVault vault, Func<IReadOnlyList<FoundLogin>, Task<FoundLogin?>> choose)
    {
        var logins = LoginFinder.For(request.Page, vault);
        if (logins.Count == 0)
        {
            return ShellAnswer.Failed(ShellProblem.NotFound, WebAddress.HostOf(request.Page));
        }

        var login = logins.Count == 1 ? logins[0] : await choose(logins).ConfigureAwait(false);
        if (login is null)
        {
            return ShellAnswer.Failed(ShellProblem.Refused);
        }

        login.Database.NoteUse(login.Entry.Id, UseKind.Filled);
        return ShellAnswer.Of(login.Entry.UserName, login.Entry.Password);
    }
}
