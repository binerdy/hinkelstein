using System.Globalization;
using System.Text;

namespace Hinkelstein.Core.Foundation.SecurityKeys;

// Reads the version from whatever a YubiKey tells about itself. Null means it cannot be said for certain.
public static class YubiKeyFirmware
{
    public const int UsbVendor = 0x1050;

    private const int FirstMajorWithFido2 = 5;

    // The FIDO2 number holds one part per byte: 0x050403 is 5.4.3.
    public static string? FromFido(uint number) => Print((int)(number >> 16), (int)(number >> 8) & 0xFF, (int)number & 0xFF);

    // The USB release number holds one part per digit: 0527 is 5.2.7.
    public static string? FromUsb(string release)
    {
        var digits = release.Replace(".", string.Empty, StringComparison.Ordinal).TrimStart('0');
        return digits.Length == 3 && digits.All(char.IsAsciiDigit) ? Print(digits[0] - '0', digits[1] - '0', digits[2] - '0') : null;
    }

    // Over NFC the management applet greets with "Virtual mgr - FW version 5.2.7".
    public static string? FromGreeting(ReadOnlySpan<byte> greeting) =>
        Version.TryParse(Encoding.ASCII.GetString(greeting).Split(' ')[^1], out var version) ? Print(version.Major, version.Minor, version.Build) : null;

    private static string? Print(int major, int minor, int patch) =>
        major == FirstMajorWithFido2 && patch >= 0 ? string.Create(CultureInfo.InvariantCulture, $"{major}.{minor}.{patch}") : null;
}
