using System.Runtime.InteropServices;

namespace Hinkelstein.Core.Foundation.Tunnels;

// One exact file with its fingerprint, so nothing else can ever be started in its place.
public sealed record TunnelRelease(Uri Address, string Sha256, long Size)
{
    private const string Folder = "https://github.com/cloudflare/cloudflared/releases/download/2026.12.2/";

    public static TunnelRelease? ForThisComputer { get; } = Find();

    public int Megabytes => (int)Math.Round(this.Size / 1_000_000.0);

    private static TunnelRelease? Find()
    {
        if (OperatingSystem.IsWindows())
        {
            return Of("cloudflared-windows-amd64.exe", "6957105ACAF646BD45A85F651057BDE93738A7124DC41D6324F8ABFE530A7264", 56006800);
        }

        return OperatingSystem.IsLinux() && !OperatingSystem.IsAndroid() && RuntimeInformation.OSArchitecture == Architecture.X64
            ? Of("cloudflared-linux-amd64", "758796D8FDEA3C095A6899865E50A7A80B99D12D63A6E0E881AC14DCB1DA51C2", 40733367)
            : null;
    }

    private static TunnelRelease Of(string file, string sha256, long size) => new(new Uri(Folder + file, UriKind.Absolute), sha256, size);
}
