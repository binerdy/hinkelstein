using Android.Content;
using Android.Service.Autofill;
using Android.Views;
using Android.Views.Autofill;
using Avalonia.Android;
using Hinkelstein.App.Foundation;
using Hinkelstein.App.Requests;
using Hinkelstein.Core.Filling;

namespace Hinkelstein.Android.Filling;

// Opens over the app that needs a login, asks for the YubiKey and hands over exactly one login.
[Activity(Name = "io.github.binerdy.hinkelstein.FillActivity", Exported = false, ExcludeFromRecents = true, NoHistory = false, TaskAffinity = "", WindowSoftInputMode = SoftInput.AdjustResize)]
internal sealed class FillActivity : AvaloniaActivity
{
    private const string AddressKey = "address";
    private const string UserNameKey = "userName";
    private const string PasswordKey = "password";

    // Secrets typed elsewhere stay in memory instead of travelling through Android.
    private static TypedLogin? toSave;
    private static int requests;

    public static IntentSender ToFill(Context context, LoginForm form)
    {
        using var intent = new Intent(context, typeof(FillActivity));
        intent.PutExtra(AddressKey, form.Address);
        intent.PutExtra(UserNameKey, form.UserName);
        intent.PutExtra(PasswordKey, form.Password);
        return Wrap(context, intent);
    }

    public static IntentSender ToSave(Context context, TypedLogin login)
    {
        toSave = login;
        using var intent = new Intent(context, typeof(FillActivity));
        return Wrap(context, intent);
    }

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        SecretWindow.Protect(this);
        base.OnCreate(savedInstanceState);
        if ((Avalonia.Application.Current as App.App)?.Workspace is not { Door: not null } workspace)
        {
            this.Finish();
            return;
        }

        this.Content = FillView.For(workspace, this.Intent?.GetStringExtra(AddressKey) is { } address ? Texts.Format("fill.for", WebAddress.HostOf(address)) : string.Empty);
        this.BackRequested += (_, back) =>
        {
            back.Handled = true;
            workspace.Dialogs.CloseAll();
            workspace.Activity.Cancel();
            this.Finish();
        };
        _ = this.AnswerAsync(new FillDesk(workspace));
    }

    // Each request needs its own number, or Android would hand an old address to a new form.
    private static IntentSender Wrap(Context context, Intent intent) =>
        PendingIntent.GetActivity(context, Interlocked.Increment(ref requests), intent, PendingIntentFlags.CancelCurrent | PendingIntentFlags.Immutable)!.IntentSender;

    private async Task AnswerAsync(FillDesk desk)
    {
        if (this.Intent?.GetStringExtra(AddressKey) is { } address)
        {
            if (await desk.FillAsync(address) is { } login)
            {
                using var answer = new Intent();
                answer.PutExtra(AutofillManager.ExtraAuthenticationResult, this.Describe(login));
                this.SetResult(Result.Ok, answer);
            }
        }
        else if (Interlocked.Exchange(ref toSave, null) is { } typed)
        {
            await desk.SaveAsync(typed.Address, typed.UserName, typed.Password);
        }

        this.Finish();
    }

    private Dataset Describe(FilledLogin login)
    {
        using var button = new RemoteViews(this.PackageName, Resource.Layout.autofill_suggestion);
        using var dataset = new Dataset.Builder(button);
        if (this.FieldOf(UserNameKey) is { } userName)
        {
            dataset.SetValue(userName, AutofillValue.ForText(login.UserName));
        }

        if (this.FieldOf(PasswordKey) is { } password)
        {
            dataset.SetValue(password, AutofillValue.ForText(login.Password));
        }

        return dataset.Build();
    }

    private AutofillId? FieldOf(string key) => this.Intent!.GetParcelableExtra(key) as AutofillId;
}
