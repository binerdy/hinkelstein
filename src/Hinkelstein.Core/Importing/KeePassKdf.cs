using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Parameters;

namespace Hinkelstein.Core.Importing;

internal static class KeePassKdf
{
    // Far beyond what KeePass uses, but a hostile file must not keep the computer busy for years.
    private const ulong MostAesRounds = 500_000_000;
    private const ulong MostMemory = 1UL << 30;
    private const ulong MostMemoryWork = 1UL << 37;
    private const int MostLanes = 64;
    private const ulong RoundsBetweenChecks = 1_000_000;

    private static readonly Guid Argon2d = new("ef636ddf-8c29-444b-91f7-a9a403e30a0c");
    private static readonly Guid Argon2id = new("9e298b19-56db-4773-b23d-fc3ec6f0a1e6");

    public static byte[] Transform(byte[] composite, KeePassHeader header, CancellationToken cancellation)
    {
        if (header.Find(KeePassHeader.Kdf) is not { } encoded)
        {
            return TransformWithAes(
                composite, header.Get(KeePassHeader.TransformSeed), BinaryPrimitives.ReadUInt64LittleEndian(header.Get(KeePassHeader.TransformRounds)), cancellation);
        }

        var settings = ReadSettings(encoded);
        var id = new Guid(settings["$UUID"], bigEndian: true);
        return id == Argon2d || id == Argon2id
            ? TransformWithArgon2(composite, settings, id == Argon2id)
            : TransformWithAes(composite, settings["S"], BinaryPrimitives.ReadUInt64LittleEndian(settings["R"]), cancellation);
    }

    private static byte[] TransformWithAes(byte[] composite, byte[] seed, ulong rounds, CancellationToken cancellation)
    {
        RequireBearable(rounds <= MostAesRounds);
        using var aes = Aes.Create();
        aes.Key = seed;
#pragma warning disable CA5358 // The KeePass format prescribes this mode here.
        aes.Mode = CipherMode.ECB;
#pragma warning restore CA5358
        aes.Padding = PaddingMode.None;
        using var encryptor = aes.CreateEncryptor();
        var block = (byte[])composite.Clone();
        for (ulong round = 0; round < rounds; round++)
        {
            if (round % RoundsBetweenChecks == 0)
            {
                cancellation.ThrowIfCancellationRequested();
            }

            encryptor.TransformBlock(block, 0, block.Length, block, 0);
        }

        return SHA256.HashData(block);
    }

    private static byte[] TransformWithArgon2(byte[] composite, Dictionary<string, byte[]> settings, bool isId)
    {
        const int BytesPerKilobyte = 1024;
        var lanes = BinaryPrimitives.ReadInt32LittleEndian(settings["P"]);
        var memory = BinaryPrimitives.ReadUInt64LittleEndian(settings["M"]);
        var iterations = BinaryPrimitives.ReadUInt64LittleEndian(settings["I"]);
        RequireBearable(lanes is > 0 and <= MostLanes && memory <= MostMemory && iterations is > 0 and <= MostMemoryWork && memory * iterations <= MostMemoryWork);
        var generator = new Argon2BytesGenerator();
        generator.Init(new Argon2Parameters.Builder(isId ? Argon2Parameters.Argon2id : Argon2Parameters.Argon2d)
            .WithVersion(BinaryPrimitives.ReadInt32LittleEndian(settings["V"]))
            .WithSalt(settings["S"])
            .WithParallelism(lanes)
            .WithMemoryAsKB((int)(memory / BytesPerKilobyte))
            .WithIterations((int)iterations)
            .Build());
        var key = new byte[SHA256.HashSizeInBytes];
        generator.GenerateBytes(composite, key);
        return key;
    }

    private static void RequireBearable(bool isBearable)
    {
        if (!isBearable)
        {
            throw new InvalidDataException("Opening this KeePass file would take too long.");
        }
    }

    private static Dictionary<string, byte[]> ReadSettings(byte[] encoded)
    {
        var settings = new Dictionary<string, byte[]>();
        var position = sizeof(ushort);
        while (encoded[position] != 0)
        {
            position++;
            var name = Encoding.UTF8.GetString(ReadPart());
            settings[name] = ReadPart();
        }

        return settings;

        byte[] ReadPart()
        {
            var length = BinaryPrimitives.ReadInt32LittleEndian(encoded.AsSpan(position));
            var part = encoded.AsSpan(position + sizeof(int), length).ToArray();
            position += sizeof(int) + length;
            return part;
        }
    }
}
