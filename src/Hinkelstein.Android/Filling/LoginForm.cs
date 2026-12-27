using Android.App.Assist;
using Android.Content.PM;
using Android.Service.Autofill;
using Android.Text;
using Android.Views;
using Android.Views.Autofill;
using Hinkelstein.Core.Filling;

namespace Hinkelstein.Android.Filling;

// The fields for user name and password on somebody else's screen, and whose screen it is.
internal sealed class LoginForm
{
    private const InputTypes WebPassword = InputTypes.ClassText | InputTypes.TextVariationWebPassword;
    private const InputTypes HiddenPassword = InputTypes.ClassText | InputTypes.TextVariationPassword;
    private const InputTypes VisiblePassword = InputTypes.ClassText | InputTypes.TextVariationVisiblePassword;
    private const InputTypes KindOfInput = InputTypes.MaskClass | InputTypes.MaskVariation;

    private readonly string package;
    private readonly string certificate;
    private readonly bool isBrowser;
    private AutofillId? lastTextField;
    private string lastText = string.Empty;
    private string? webHost;
    private string? webScheme;

    private LoginForm(string package, string certificate, bool isBrowser)
    {
        this.package = package;
        this.certificate = certificate;
        this.isBrowser = isBrowser;
    }

    public AutofillId? UserName { get; private set; }

    public AutofillId? Password { get; private set; }

    public string TypedUserName { get; private set; } = string.Empty;

    public string TypedPassword { get; private set; } = string.Empty;

    public IEnumerable<AutofillId> Fields => new[] { this.UserName, this.Password }.OfType<AutofillId>();

    // Any app can claim to show a website, so only browsers are believed.
    public string Address => this.webHost is not null && this.isBrowser
        ? $"{this.webScheme ?? Uri.UriSchemeHttps}://{this.webHost}"
        : WebAddress.OfAndroidApp(this.package, this.certificate);

    private bool IsSafe => this.webHost is null || WebAddress.IsProtected($"{this.webScheme ?? Uri.UriSchemeHttps}://{this.webHost}");

    public static LoginForm? Find(IList<FillContext>? contexts, PackageManager packages)
    {
        if (contexts is not [.., var latest]
            || latest.Structure?.ActivityComponent?.PackageName is not { } package
            || AppCertificate.FingerprintOf(packages, package) is not { } certificate)
        {
            return null;
        }

        var form = new LoginForm(package, certificate, KnownBrowsers.Include(packages, package));
        for (var window = 0; window < latest.Structure.WindowNodeCount; window++)
        {
            form.Read(latest.Structure.GetWindowNodeAt(window)?.RootViewNode, frame: null);
        }

        return form.IsSafe && form.Fields.Any() ? form : null;
    }

    public bool IsFrom(string candidate) => this.package == candidate;

    private static bool IsUserName(AssistStructure.ViewNode node) =>
        HasHint(node, View.AutofillHintUsername, View.AutofillHintEmailAddress, "username", "email");

    private static bool IsPassword(AssistStructure.ViewNode node) =>
        HasHint(node, View.AutofillHintPassword, "current-password", "new-password")
        || HtmlInputType(node) == "password"
        || (node.InputType & KindOfInput) is WebPassword or HiddenPassword or VisiblePassword;

    private static bool IsTextField(AssistStructure.ViewNode node) =>
        HtmlInputType(node) is "text" or "email" or "tel"
        || (node.AutofillType == AutofillType.Text && (node.InputType & InputTypes.MaskClass) == InputTypes.ClassText);

    private static bool HasHint(AssistStructure.ViewNode node, params string[] hints) =>
        node.GetAutofillHints()?.Any(hint => hints.Contains(hint, StringComparer.OrdinalIgnoreCase)) == true;

    private static string? HtmlInputType(AssistStructure.ViewNode node) =>
        node.HtmlInfo?.Attributes?.FirstOrDefault(attribute => attribute.First?.ToString() == "type")?.Second?.ToString();

    private void Read(AssistStructure.ViewNode? node, string? frame)
    {
        if (node is null)
        {
            return;
        }

        if (!string.IsNullOrEmpty(node.WebDomain))
        {
            frame = node.WebDomain;
            this.webHost ??= node.WebDomain;
            this.webScheme ??= node.WebScheme;
        }

        // A frame from another website inside the page must not receive the login of the page.
        if (node.AutofillId is { } field && frame == this.webHost)
        {
            this.Consider(node, field);
        }

        for (var child = 0; child < node.ChildCount; child++)
        {
            this.Read(node.GetChildAt(child), frame);
        }
    }

    private void Consider(AssistStructure.ViewNode node, AutofillId field)
    {
        var typed = node.AutofillValue is { IsText: true } value ? value.TextValue ?? string.Empty : string.Empty;
        if (IsPassword(node))
        {
            if (this.Password is null)
            {
                this.Password = field;
                this.TypedPassword = typed;
                this.UserName ??= this.lastTextField;
                this.TypedUserName = this.TypedUserName.Length > 0 ? this.TypedUserName : this.lastText;
            }
        }
        else if (IsUserName(node))
        {
            this.UserName = field;
            this.TypedUserName = typed;
        }
        else if (IsTextField(node))
        {
            this.lastTextField = field;
            this.lastText = typed;
        }
    }
}
