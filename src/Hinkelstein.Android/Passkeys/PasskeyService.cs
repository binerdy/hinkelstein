using System.Runtime.Versioning;
using Android.Content;
using Android.OS;
using AndroidX.Credentials.Provider;
using Hinkelstein.App.Foundation;

namespace Hinkelstein.Android.Passkeys;

// Android asks here for passkeys. The vault is locked, so the answer is only a button that leads to the YubiKey.
[SupportedOSPlatform("android34.0")]
[Service(Name = "io.github.binerdy.hinkelstein.PasskeyService", Exported = true, Label = "Hinkelstein", Permission = global::Android.Manifest.Permission.BindCredentialProviderService)]
[IntentFilter([ServiceInterface])]
[MetaData("android.credentials.provider", Resource = "@xml/passkeys")]
public sealed class PasskeyService : CredentialProviderService
{
    public override void OnBeginGetCredentialRequest(BeginGetCredentialRequest request, CancellationSignal cancellationSignal, IOutcomeReceiver callback)
    {
        using var response = new BeginGetCredentialResponse.Builder();
        foreach (var wish in request.BeginGetCredentialOptions.OfType<BeginGetPublicKeyCredentialOption>())
        {
            response.AddCredentialEntry(new PublicKeyCredentialEntry.Builder(this, Texts.Get("passkey.entry"), PasskeyActivity.Offer(this), wish).Build());
        }

        callback.OnResult(response.Build());
    }

    public override void OnBeginCreateCredentialRequest(BeginCreateCredentialRequest request, CancellationSignal cancellationSignal, IOutcomeReceiver callback)
    {
        using var response = new BeginCreateCredentialResponse.Builder();
        if (request is BeginCreatePublicKeyCredentialRequest)
        {
            response.AddCreateEntry(new CreateEntry.Builder(Texts.Get("passkey.entry"), PasskeyActivity.Offer(this)).Build());
        }

        callback.OnResult(response.Build());
    }

    public override void OnClearCredentialStateRequest(ProviderClearCredentialStateRequest request, CancellationSignal cancellationSignal, IOutcomeReceiver callback) =>
        callback.OnResult(null);
}
