using System.Runtime.Versioning;
using Android.Content;
using Android.Views;
using AndroidX.Credentials;
using AndroidX.Credentials.Exceptions;
using AndroidX.Credentials.Exceptions.DomErrors;
using AndroidX.Credentials.Exceptions.PublicKeyCredential;
using AndroidX.Credentials.Provider;
using Hinkelstein.Android.Filling;
using Hinkelstein.App.Foundation;
using Hinkelstein.App.Requests;
using Hinkelstein.Core.Passkeys;

namespace Hinkelstein.Android.Passkeys;

[SupportedOSPlatform("android34.0")]
[Activity(Name = "io.github.binerdy.hinkelstein.PasskeyActivity", Exported = false, ExcludeFromRecents = true, NoHistory = false, TaskAffinity = "", WindowSoftInputMode = SoftInput.AdjustResize)]
internal sealed class PasskeyActivity : AnswerActivity
{
    private static int requests;

    protected override string Asking
    {
        get
        {
            var (caller, wish, isNew) = this.Read();
            var site = AskingApp.Describe(caller, clientDataHash: null) is { } page ? PasskeyDesk.SiteIn(page, isNew, wish) : null;
            return Texts.Format(isNew ? "passkey.new" : "fill.for", site ?? caller?.PackageName ?? string.Empty);
        }
    }

    // Android writes the wish into this intent when the user chooses the button, so it has to be mutable.
    public static PendingIntent Offer(Context context)
    {
        using var intent = new Intent(context, typeof(PasskeyActivity));
        return PendingIntent.GetActivity(context, Interlocked.Increment(ref requests), intent, PendingIntentFlags.CancelCurrent | PendingIntentFlags.Mutable)!;
    }

    protected override async Task AnswerAsync(FillDesk desk)
    {
        var (caller, wish, isNew) = this.Read();
        var result = AskingApp.Describe(caller, this.ClientDataHash()) is { } page
            ? await desk.UsePasskeyAsync(page, isNew, wish)
            : new PasskeyResult(PasskeyProblem.NotAllowed);
        using var answer = new Intent();
        if (isNew)
        {
            WriteCreated(answer, result);
        }
        else
        {
            WriteSignedIn(answer, result);
        }

        this.SetResult(Result.Ok, answer);
    }

    private static void WriteCreated(Intent answer, PasskeyResult result)
    {
        if (result.Problem == PasskeyProblem.None)
        {
            PendingIntentHandler.SetCreateCredentialResponse(answer, new CreatePublicKeyCredentialResponse(result.Answer));
            return;
        }

        PendingIntentHandler.SetCreateCredentialException(answer, result.Problem switch
        {
            PasskeyProblem.AlreadyThere => new CreatePublicKeyCredentialDomException(new InvalidStateError()),
            PasskeyProblem.NotSupported => new CreatePublicKeyCredentialDomException(new NotSupportedError()),
            PasskeyProblem.Refused => new CreateCredentialCancellationException(),
            _ => new CreateCredentialUnknownException(),
        });
    }

    private static void WriteSignedIn(Intent answer, PasskeyResult result)
    {
        if (result.Problem == PasskeyProblem.None)
        {
            PendingIntentHandler.SetGetCredentialResponse(answer, new GetCredentialResponse(new PublicKeyCredential(result.Answer)));
            return;
        }

        PendingIntentHandler.SetGetCredentialException(answer, result.Problem switch
        {
            PasskeyProblem.NotFound => new NoCredentialException(),
            PasskeyProblem.Refused => new GetCredentialCancellationException(),
            _ => new GetCredentialUnknownException(),
        });
    }

    private static GetPublicKeyCredentialOption? SignInOf(ProviderGetCredentialRequest? request) =>
        request?.CredentialOptions.OfType<GetPublicKeyCredentialOption>().FirstOrDefault();

    private (CallingAppInfo? Caller, string Wish, bool IsNew) Read()
    {
        if (PendingIntentHandler.RetrieveProviderCreateCredentialRequest(this.Intent!) is { CallingRequest: CreatePublicKeyCredentialRequest wish } creation)
        {
            return (creation.CallingAppInfo, wish.RequestJson, true);
        }

        var signIn = PendingIntentHandler.RetrieveProviderGetCredentialRequest(this.Intent!);
        return (signIn?.CallingAppInfo, SignInOf(signIn)?.RequestJson ?? string.Empty, false);
    }

    private byte[]? ClientDataHash() =>
        PendingIntentHandler.RetrieveProviderCreateCredentialRequest(this.Intent!)?.CallingRequest is CreatePublicKeyCredentialRequest wish
            ? wish.GetClientDataHash()
            : SignInOf(PendingIntentHandler.RetrieveProviderGetCredentialRequest(this.Intent!))?.GetClientDataHash();
}
