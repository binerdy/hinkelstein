using System.Runtime.Versioning;
using System.Text.Json;
using Microsoft.Win32;

namespace Hinkelstein.Cli.Browser;

// Tells the browsers that our extension, and no other, may start hink.
internal static class BrowserRegistration
{
    public const string ChromiumId = "bcakdgmglhapcjfehlbmhidmgmonmfkm";
    public const string FirefoxId = "hinkelstein@binerdy.github.io";

    private const string HostName = "io.github.binerdy.hinkelstein";

    private static readonly string[] ChromiumKeys =
    [
        @"Software\Google\Chrome\NativeMessagingHosts",
        @"Software\Microsoft\Edge\NativeMessagingHosts",
        @"Software\BraveSoftware\Brave-Browser\NativeMessagingHosts",
        @"Software\Chromium\NativeMessagingHosts",
    ];

    private static readonly string[] FirefoxKeys = [@"Software\Mozilla\NativeMessagingHosts"];

    private static readonly string[] ChromiumFolders =
    [
        ".config/google-chrome/NativeMessagingHosts",
        ".config/microsoft-edge/NativeMessagingHosts",
        ".config/chromium/NativeMessagingHosts",
    ];

    private static readonly string[] FirefoxFolders = [".mozilla/native-messaging-hosts"];

    private static string Home => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    public static int Install()
    {
        var chromium = Describe(origins: [$"chrome-extension://{ChromiumId}/"], extensions: null);
        var firefox = Describe(origins: null, extensions: [FirefoxId]);
        if (OperatingSystem.IsWindows())
        {
            Register(ChromiumKeys, "chromium.json", chromium);
            Register(FirefoxKeys, "firefox.json", firefox);
        }
        else
        {
            Write(ChromiumFolders, chromium);
            Write(FirefoxFolders, firefox);
        }

        Console.WriteLine("Done. Restart the browser, then press Ctrl+Shift+H on a login page.");
        return 0;
    }

    public static int Remove()
    {
        if (OperatingSystem.IsWindows())
        {
            foreach (var key in ChromiumKeys.Concat(FirefoxKeys))
            {
                Registry.CurrentUser.DeleteSubKey($@"{key}\{HostName}", throwOnMissingSubKey: false);
            }
        }
        else
        {
            foreach (var path in ChromiumFolders.Concat(FirefoxFolders).Select(PathIn))
            {
                File.Delete(path);
            }
        }

        Console.WriteLine("The browsers can no longer reach Hinkelstein.");
        return 0;
    }

    private static byte[] Describe(IReadOnlyList<string>? origins, IReadOnlyList<string>? extensions) =>
        JsonSerializer.SerializeToUtf8Bytes(
            new HostManifest(HostName, "Hinkelstein", Environment.ProcessPath!, "stdio", origins, extensions), BrowserJson.Default.HostManifest);

    [SupportedOSPlatform("windows")]
    private static void Register(string[] keys, string fileName, byte[] manifest)
    {
        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HinkelsteinData", "browser");
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, fileName);
        File.WriteAllBytes(path, manifest);
        foreach (var key in keys)
        {
            using var host = Registry.CurrentUser.CreateSubKey($@"{key}\{HostName}");
            host.SetValue(null, path);
        }
    }

    private static void Write(string[] folders, byte[] manifest)
    {
        foreach (var path in folders.Select(PathIn))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, manifest);
        }
    }

    private static string PathIn(string folder) => Path.Combine(Home, folder, $"{HostName}.json");
}
