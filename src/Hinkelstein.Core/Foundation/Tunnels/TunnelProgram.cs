using System.Security.Cryptography;

namespace Hinkelstein.Core.Foundation.Tunnels;

// Cloudflare's program for the tunnel. It is fetched once the user agreed and checked before every start.
public sealed class TunnelProgram(string folder, TunnelRelease release)
{
    private const int PartSize = 128 * 1024;

    public string File { get; } = Path.Combine(folder, OperatingSystem.IsWindows() ? "cloudflared.exe" : "cloudflared");

    public async Task<bool> IsReadyAsync(CancellationToken cancellation)
    {
        if (!System.IO.File.Exists(this.File))
        {
            return false;
        }

        await using var content = System.IO.File.OpenRead(this.File);
        return Convert.ToHexString(await SHA256.HashDataAsync(content, cancellation).ConfigureAwait(false)) == release.Sha256;
    }

    public async Task FetchAsync(HttpClient http, CancellationToken cancellation)
    {
        Directory.CreateDirectory(folder);
        var loading = this.File + ".part";
        try
        {
            using var response = await http.GetAsync(release.Address, HttpCompletionOption.ResponseHeadersRead, cancellation).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            await using (var source = await response.Content.ReadAsStreamAsync(cancellation).ConfigureAwait(false))
            {
                await this.SaveAsync(source, loading, cancellation).ConfigureAwait(false);
            }

            if (!OperatingSystem.IsWindows())
            {
                System.IO.File.SetUnixFileMode(loading, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            }

            System.IO.File.Move(loading, this.File, overwrite: true);
        }
        finally
        {
            System.IO.File.Delete(loading);
        }
    }

    private async Task SaveAsync(Stream source, string path, CancellationToken cancellation)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        await using var target = System.IO.File.Create(path);
        var part = new byte[PartSize];
        while (await source.ReadAsync(part, cancellation).ConfigureAwait(false) is var length and > 0)
        {
            hash.AppendData(part, 0, length);
            await target.WriteAsync(part.AsMemory(0, length), cancellation).ConfigureAwait(false);
            if (target.Length > release.Size)
            {
                break;
            }
        }

        if (Convert.ToHexString(hash.GetHashAndReset()) != release.Sha256)
        {
            throw new CryptographicException("The downloaded cloudflared is not the expected file, so it was thrown away.");
        }
    }
}
