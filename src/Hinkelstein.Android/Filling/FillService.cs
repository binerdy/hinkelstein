using Android.Content;
using Android.OS;
using Android.Service.Autofill;
using Hinkelstein.App.Foundation;

namespace Hinkelstein.Android.Filling;

// Android asks here for logins. The answer is only a button; the login itself comes after the YubiKey.
[Service(Name = "io.github.binerdy.hinkelstein.FillService", Exported = true, Label = "Hinkelstein", Permission = global::Android.Manifest.Permission.BindAutofillService)]
[IntentFilter([ServiceInterface])]
[MetaData("android.autofill", Resource = "@xml/autofill")]
public sealed class FillService : AutofillService
{
    public override void OnFillRequest(FillRequest request, CancellationSignal cancellationSignal, FillCallback callback)
    {
        var form = LoginForm.Find(request.FillContexts, this.PackageManager!);
        callback.OnSuccess(form is null || form.IsFrom(this.PackageName!) ? null : this.Offer(form));
    }

    public override void OnSaveRequest(SaveRequest request, SaveCallback callback)
    {
        if (LoginForm.Find(request.FillContexts, this.PackageManager!) is not { TypedPassword.Length: > 0 } form)
        {
            callback.OnSuccess();
            return;
        }

        callback.OnSuccess(FillActivity.ToSave(this, new TypedLogin(form.Address, form.TypedUserName, form.TypedPassword)));
    }

    private FillResponse Offer(LoginForm form)
    {
        using var button = new RemoteViews(this.PackageName, Resource.Layout.autofill_suggestion);
        button.SetTextViewText(Resource.Id.suggestion, Texts.Get("fill.with"));
        using var offer = new Dataset.Builder(button);
        foreach (var field in form.Fields)
        {
            offer.SetValue(field, null);
        }

        offer.SetAuthentication(FillActivity.ToFill(this, form));

        using var response = new FillResponse.Builder();
        response.AddDataset(offer.Build());
        if (form.Password is not null)
        {
            using var saving = new SaveInfo.Builder(SaveDataType.Password | SaveDataType.Username, [form.Password]);
            if (form.UserName is not null)
            {
                saving.SetOptionalIds([form.UserName]);
            }

            response.SetSaveInfo(saving.Build()!);
        }

        return response.Build();
    }
}
