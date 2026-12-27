using Microsoft.Win32;

namespace Hinkelstein.Desktop.Windows;

// Lets every shell of the user find hink, which lies next to the app.
internal static class CommandPath
{
    private const string EnvironmentKey = "Environment";
    private const string Name = "Path";

    private static string Folder => AppContext.BaseDirectory.TrimEnd('\\');

    public static void Add() => Change(folders => folders.Append(Folder));

    public static void Remove() => Change(folders => folders);

    private static void Change(Func<IEnumerable<string>, IEnumerable<string>> change)
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        using var key = Registry.CurrentUser.CreateSubKey(EnvironmentKey);

        // Reading it expanded would freeze variables such as %USERPROFILE% for all other programs.
        var current = key.GetValue(Name, string.Empty, RegistryValueOptions.DoNotExpandEnvironmentNames) as string ?? string.Empty;
        var others = current.Split(';', StringSplitOptions.RemoveEmptyEntries).Where(folder => !folder.Equals(Folder, StringComparison.OrdinalIgnoreCase));
        key.SetValue(Name, string.Join(';', change(others)), RegistryValueKind.ExpandString);
    }
}
