using Avalonia.Input;
using Avalonia.Input.Platform;

namespace Hinkelstein.App.Foundation;

public sealed class SecretClipboard(Func<IClipboard?> clipboard, Func<string, TimeSpan, bool> copyInOwnWay)
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(30);

    // Windows keeps marked content out of its clipboard history and cloud clipboard.
    private static readonly DataFormat<byte[]>[] KeepOut =
    [
        DataFormat.CreateBytesPlatformFormat("ExcludeClipboardContentFromMonitorProcessing"),
        DataFormat.CreateBytesPlatformFormat("CanIncludeInClipboardHistory"),
        DataFormat.CreateBytesPlatformFormat("CanUploadToCloudClipboard"),
    ];

    // The clipboard history of KDE leaves out what carries this mark; others are following.
    private static readonly DataFormat<string> LinuxHint = DataFormat.CreateStringPlatformFormat("x-kde-passwordManagerHint");

    public async Task CopyAsync(string secret)
    {
        if (copyInOwnWay(secret, Lifetime) || clipboard() is not { } target)
        {
            return;
        }

        var item = DataTransferItem.CreateText(secret);
        if (OperatingSystem.IsWindows())
        {
            foreach (var format in KeepOut)
            {
                item.Set(format, new byte[sizeof(int)]);
            }
        }

        if (OperatingSystem.IsLinux())
        {
            item.Set(LinuxHint, "secret");
        }

        var content = new DataTransfer();
        content.Add(item);
        await target.SetDataAsync(content);
        _ = ClearLaterAsync(target, secret);
    }

    private static async Task ClearLaterAsync(IClipboard target, string secret)
    {
        await Task.Delay(Lifetime);
        if (await target.TryGetTextAsync() == secret)
        {
            await target.ClearAsync();
        }
    }
}
