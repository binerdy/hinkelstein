using Android.Runtime;
using Avalonia;
using Avalonia.Android;

namespace Hinkelstein.Android;

[Application(AllowBackup = false, DataExtractionRules = "@xml/data_extraction_rules", Icon = "@mipmap/icon", Label = "Hinkelstein", SupportsRtl = true, Theme = "@style/Hinkelstein")]
internal sealed class HinkelsteinApplication(nint handle, JniHandleOwnership ownership) : AvaloniaAndroidApplication<App.App>(handle, ownership)
{
    public Foreground? Foreground { get; private set; }

    public override void OnCreate()
    {
        this.Foreground = new Foreground();
        var platform = new AndroidPlatform(this, this.Foreground);
        App.App.CreatePlatform = () => platform;
        base.OnCreate();
    }

    protected override AppBuilder CustomizeAppBuilder(AppBuilder builder) => base.CustomizeAppBuilder(builder).WithInterFont();
}
