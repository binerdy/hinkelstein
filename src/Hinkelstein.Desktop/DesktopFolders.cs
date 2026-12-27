namespace Hinkelstein.Desktop;

internal static class DesktopFolders
{
    // Not "Hinkelstein": the installer owns that folder and would delete the vault when uninstalling.
    public static string Data { get; } = Environment.GetEnvironmentVariable("HINKELSTEIN_DATA")
        ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.Create), "HinkelsteinData");
}
