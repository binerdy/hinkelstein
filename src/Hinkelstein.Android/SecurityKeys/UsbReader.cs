using Android.Content;
using Android.Hardware.Usb;
using Hinkelstein.Core.Foundation.SecurityKeys;

namespace Hinkelstein.Android.SecurityKeys;

internal static class UsbReader
{
    private static readonly TimeSpan LookAgain = TimeSpan.FromMilliseconds(500);

    public static async Task<IKeyConnection> WaitAsync(Activity activity, CancellationToken cancellation)
    {
        var usb = (UsbManager)activity.GetSystemService(Context.UsbService)!;
        HashSet<string> asked = [];
        while (true)
        {
            foreach (var device in usb.DeviceList!.Values)
            {
                if (FindKeyInterface(device) is not { } key)
                {
                    continue;
                }

                if (usb.HasPermission(device))
                {
                    return new UsbConnection(usb.OpenDevice(device)!, key, device.VendorId == YubiKeyFirmware.UsbVendor ? YubiKeyFirmware.FromUsb(device.Version) : null);
                }

                if (asked.Add(device.DeviceName))
                {
                    using var answer = new Intent("io.github.binerdy.hinkelstein.USB").SetPackage(activity.PackageName);
                    usb.RequestPermission(device, PendingIntent.GetBroadcast(activity, 0, answer, PendingIntentFlags.Immutable));
                }
            }

            await Task.Delay(LookAgain, cancellation);
        }
    }

    // Keyboards only talk; a security key also listens.
    private static UsbInterface? FindKeyInterface(UsbDevice device) =>
        Enumerable.Range(0, device.InterfaceCount)
            .Select(device.GetInterface)
            .FirstOrDefault(candidate => candidate.InterfaceClass == UsbClass.Hid && candidate.EndpointCount == 2
                && candidate.GetEndpoint(0)!.Direction != candidate.GetEndpoint(1)!.Direction);
}
