using System.Text.Json;

namespace Hinkelstein.App.Settings;

public sealed class SettingsFile
{
    private readonly string path;

    public SettingsFile(string folder)
    {
        this.path = Path.Combine(folder, "settings.json");
        this.Current = this.Load();
    }

    public AppSettings Current { get; private set; }

    public void Change(Func<AppSettings, AppSettings> change)
    {
        this.Current = change(this.Current);
        Directory.CreateDirectory(Path.GetDirectoryName(this.path)!);
        File.WriteAllText(this.path, JsonSerializer.Serialize(this.Current, SettingsJson.Default.AppSettings));
    }

    private AppSettings Load()
    {
        try
        {
            return JsonSerializer.Deserialize(File.ReadAllText(this.path), SettingsJson.Default.AppSettings) ?? new AppSettings();
        }
        catch (Exception exception) when (exception is IOException or JsonException)
        {
            return new AppSettings();
        }
    }
}
