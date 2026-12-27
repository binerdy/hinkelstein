using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using Hinkelstein.Core.Keys;

namespace Hinkelstein.Core.Backups;

// Everything in one file, still encrypted. Its finder sees its date, rounded size, number of databases and the names of the YubiKeys.
internal static class Archive
{
    public const string Extension = ".hinkelstein";
    public const string LockName = "vault.lock";
    public const string KeysName = "keys";

    private const int Format = 1;
    private const int SizeStep = 256 * 1024;
    private const string IndexName = "index.json";
    private const string PaddingName = "padding";

    public static async Task WriteAsync(
        Stream target, string vault, DateTimeOffset now, IEnumerable<(string Name, byte[] Content)> files, CancellationToken cancellation)
    {
        await using var archive = new ZipArchive(target, ZipArchiveMode.Create, leaveOpen: true);
        var hashes = new Dictionary<string, string>();
        long size = 0;
        foreach (var (name, content) in files)
        {
            hashes[name] = Convert.ToHexString(SHA256.HashData(content));
            size += content.Length;
            await AddAsync(archive, name, content, cancellation).ConfigureAwait(false);
        }

        var index = new ArchiveIndex(Format, vault, now, hashes);
        await AddAsync(archive, IndexName, JsonSerializer.SerializeToUtf8Bytes(index, BackupsJson.Default.ArchiveIndex), cancellation).ConfigureAwait(false);
        await AddAsync(archive, PaddingName, RandomNumberGenerator.GetBytes((int)(SizeStep - (size % SizeStep))), cancellation).ConfigureAwait(false);
    }

    public static async Task<(VaultLock Lock, IReadOnlyDictionary<string, byte[]> Files)> ReadAsync(Stream source, CancellationToken cancellation)
    {
        try
        {
            await using var archive = new ZipArchive(source, ZipArchiveMode.Read, leaveOpen: true);
            var index = JsonSerializer.Deserialize(
                await ReadEntryAsync(archive, IndexName, cancellation).ConfigureAwait(false), BackupsJson.Default.ArchiveIndex);
            if (index?.Format != Format)
            {
                throw new BackupDamagedException("This file was written by a newer version or is no backup.");
            }

            var files = new Dictionary<string, byte[]>();
            foreach (var (name, hash) in index.Hashes)
            {
                var content = await ReadEntryAsync(archive, name, cancellation).ConfigureAwait(false);
                files[name] = Convert.ToHexString(SHA256.HashData(content)) == hash
                    ? content
                    : throw new BackupDamagedException($"{name} is damaged.");
            }

            return (JsonSerializer.Deserialize(files[LockName], BackupsJson.Default.VaultLock)!, files);
        }
        catch (Exception exception) when (exception is InvalidDataException or JsonException or KeyNotFoundException)
        {
            throw new BackupDamagedException("The file is damaged or no backup.", exception);
        }
    }

    private static async Task AddAsync(ZipArchive archive, string name, byte[] content, CancellationToken cancellation)
    {
        await using var entry = await archive.CreateEntry(name, CompressionLevel.NoCompression).OpenAsync(cancellation).ConfigureAwait(false);
        await entry.WriteAsync(content, cancellation).ConfigureAwait(false);
    }

    private static async Task<byte[]> ReadEntryAsync(ZipArchive archive, string name, CancellationToken cancellation)
    {
        var entry = archive.GetEntry(name) ?? throw new BackupDamagedException($"{name} is missing.");
        if (entry.CompressedLength != entry.Length)
        {
            // We never compress; a small file that unpacks to gigabytes is an attack.
            throw new BackupDamagedException($"{name} has an unexpected size.");
        }

        await using var stream = await entry.OpenAsync(cancellation).ConfigureAwait(false);
        using var content = new MemoryStream();
        await stream.CopyToAsync(content, cancellation).ConfigureAwait(false);
        return content.ToArray();
    }
}
