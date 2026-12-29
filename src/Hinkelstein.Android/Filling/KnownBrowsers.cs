using System.Text.Json.Nodes;
using Android.Content.PM;

namespace Hinkelstein.Android.Filling;

// Browsers and the SHA-256 of their certificates, from https://www.gstatic.com/gpm-passkeys-privileged-apps/apps.json.
internal static class KnownBrowsers
{
    private static readonly Dictionary<string, string[]> Certificates = new()
    {
        ["com.android.chrome"] = ["F0FD6C5B410F25CB25C3B53346C8972FAE30F8EE7411DF910480AD6B2D60DB83"],
        ["com.chrome.beta"] =
        [
            "DA633D34B69E63AE2103B49D53CE052FC5F7F3C53AAB94FDC2A208BDFD14249C",
            "3D7A1223019AA39D9EA0E3436AB7C0896BFB4FB679F4DE5FE7C23F326C8F994A",
        ],
        ["com.brave.browser"] = ["9C2DB70513515FDBFBBC585B3EDF3D7123D4DC67C94FFD306361C1D79BBF18AC"],
        ["com.duckduckgo.mobile.android"] = ["BB7BB31C573C46A1DA7FC5C528A6ACF432108456FEEC50810C7F33694EB3D2D4"],
        ["com.microsoft.emmx"] = ["01E1999710A82C2749B4D50C445DC85D670B6136089D0A766A73827C82A1EAC9"],
        ["com.opera.browser"] = ["5D6AFBF87F652AF04647ADA0DF634CF22370900B164B09D50BD23AA2CB5285B8"],
        ["com.sec.android.app.sbrowser"] = ["34DF0E7A9F1CF1892E45C056B4973CD81CCF148A4050D11AEA4AC5A65F900A42"],
        ["com.vivaldi.browser"] = ["E8A78544655BA8C09817F732768F5689B1662EC4B2BC5A0BC0EC138D33CA3D1E"],
        ["org.chromium.chrome"] = ["C6ADB8B83C6D4C17D292AFDE56FD488A51D316FF8F2C11C5410223BFF8A7DBB3"],
        ["org.mozilla.fenix"] = ["5004779088E7F988D5BC5CC5F8798FEBF4F8CD084A1B2A46EFD4C8EE4AEAF211"],
        ["org.mozilla.firefox"] = ["A78B62A5165B4494B2FEAD9E76A280D22D937FEE6251AECE599446B2EA319B04"],
        ["org.mozilla.firefox_beta"] = ["A78B62A5165B4494B2FEAD9E76A280D22D937FEE6251AECE599446B2EA319B04"],
        ["org.mozilla.focus"] = ["6203A473BE36D64EE37F87FA500EDBC79EAB930610AB9B9FA4CA7D5C1F1B4FFC"],
    };

    // The same list in the format of Android.
    public static string List { get; } = new JsonObject
    {
        ["apps"] = new JsonArray([.. Certificates.Select(browser => new JsonObject
        {
            ["type"] = "android",
            ["info"] = new JsonObject
            {
                ["package_name"] = browser.Key,
                ["signatures"] = new JsonArray([.. browser.Value.Select(certificate => new JsonObject
                {
                    ["build"] = "release",
                    ["cert_fingerprint_sha256"] = string.Join(':', certificate.Chunk(2).Select(pair => new string(pair))),
                })]),
            },
        })]),
    }.ToJsonString();

    public static bool Include(PackageManager packages, string package) =>
        Certificates.GetValueOrDefault(package, []).Any(certificate => AppCertificate.Is(packages, package, certificate));
}
