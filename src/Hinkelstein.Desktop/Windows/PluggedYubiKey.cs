using System.Runtime.InteropServices;
using Hinkelstein.Core.Foundation.SecurityKeys;

namespace Hinkelstein.Desktop.Windows;

// Windows keeps the YubiKey to itself but lists what is plugged in, together with its release number.
internal static class PluggedYubiKey
{
    private const string Bus = "USB";
    private const string Release = "&REV_";
    private const uint OfBus = 0x1;
    private const uint OnlyPresent = 0x100;
    private const uint HardwareIds = 2;

    private static readonly string Prefix = $@"{Bus}\VID_{YubiKeyFirmware.UsbVendor:X4}&";

    public static string? ReadFirmware()
    {
        // With several keys plugged in, nobody can tell which one was touched.
        return ListDevices().Where(IsWholeYubiKey).ToList() is [var only]
            && ReadHardwareIds(only).FirstOrDefault(id => id.Contains(Release, StringComparison.OrdinalIgnoreCase)) is { } id
                ? YubiKeyFirmware.FromUsb(id[(id.IndexOf(Release, StringComparison.OrdinalIgnoreCase) + Release.Length)..])
                : null;
    }

    private static bool IsWholeYubiKey(string device) =>
        device.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase) && !device.Contains("&MI_", StringComparison.OrdinalIgnoreCase);

    private static string[] ListDevices()
    {
        if (NativeMethods.GetDeviceListSize(out var size, Bus, OfBus | OnlyPresent) != 0)
        {
            return [];
        }

        var list = new char[size];
        return NativeMethods.GetDeviceList(Bus, list, size, OfBus | OnlyPresent) == 0 ? Split(list) : [];
    }

    private static string[] ReadHardwareIds(string device)
    {
        var list = new char[1024];
        var size = (uint)(list.Length * sizeof(char));
        return NativeMethods.LocateDevice(out var node, device, 0) == 0
            && NativeMethods.GetDeviceProperty(node, HardwareIds, 0, MemoryMarshal.AsBytes(list.AsSpan()), ref size, 0) == 0
                ? Split(list)
                : [];
    }

    private static string[] Split(char[] list) => new string(list).Split('\0', StringSplitOptions.RemoveEmptyEntries);
}
