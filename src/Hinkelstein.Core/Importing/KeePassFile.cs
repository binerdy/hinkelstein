using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Engines;
using Org.BouncyCastle.Crypto.Parameters;

namespace Hinkelstein.Core.Importing;

// Opens KDBX 3.1 and 4 as described at https://keepass.info/help/kb/kdbx.html.
internal static class KeePassFile
{
    private const int SignatureSize = 12;
    private const int HashSize = 32;
    private const int VersionWithHmac = 4;
    private const int LargestContent = 512 * 1024 * 1024;

    private static readonly Guid Aes = new("31c1f2e6-bf71-4350-be58-05216afc5aff");
    private static readonly Guid ChaCha20 = new("d6038a2b-8b6f-4cb5-a524-339a31dbb59a");

    private static ReadOnlySpan<byte> Signature => [0x03, 0xD9, 0xA2, 0x9A, 0x67, 0xFB, 0x4B, 0xB5];

    public static bool IsKeePass(ReadOnlySpan<byte> file) => file.StartsWith(Signature);

    public static KeePassContent Open(ReadOnlyMemory<byte> file, string password, CancellationToken cancellation)
    {
        try
        {
            var version = BinaryPrimitives.ReadUInt16LittleEndian(file.Span[10..]);
            var header = KeePassHeader.Read(file[SignatureSize..], version >= VersionWithHmac ? sizeof(int) : sizeof(ushort));
            var headerBytes = file[..(SignatureSize + header.Size)];
            var body = file[headerBytes.Length..];
            var composite = SHA256.HashData(SHA256.HashData(Encoding.UTF8.GetBytes(password)));
            var transformed = KeePassKdf.Transform(composite, header, cancellation);
            return version >= VersionWithHmac
                ? OpenVersion4(headerBytes, header, body, transformed)
                : OpenVersion3(header, body, transformed);
        }
        catch (Exception exception) when (exception is ArgumentOutOfRangeException or KeyNotFoundException or InvalidDataException or XmlException or IndexOutOfRangeException)
        {
            throw new ImportException("The KeePass file is damaged.", exception);
        }
    }

    private static KeePassContent OpenVersion4(ReadOnlyMemory<byte> headerBytes, KeePassHeader header, ReadOnlyMemory<byte> body, byte[] transformed)
    {
        var hmacBase = SHA512.HashData([.. header.Get(KeePassHeader.Seed), .. transformed, 1]);
        var expected = HMACSHA256.HashData(BlockKey(hmacBase, ulong.MaxValue), headerBytes.Span);
        if (!CryptographicOperations.FixedTimeEquals(expected, body.Span.Slice(HashSize, HashSize)))
        {
            throw new ImportException(ImportProblem.WrongPassword);
        }

        var plaintext = Decrypt(header, transformed, ReadHmacBlocks(body[(2 * HashSize)..], hmacBase));
        var content = header.IsCompressed ? Unzip(plaintext) : plaintext;
        var inner = KeePassHeader.Read(content, sizeof(int));
        var files = inner.Fields.Where(field => field.Id == KeePassHeader.InnerFile)
            .Select((field, index) => (Key: index.ToString(System.Globalization.CultureInfo.InvariantCulture), Value: field.Data[1..]))
            .ToDictionary(file => file.Key, file => file.Value);
        var cipher = InnerCipher(BinaryPrimitives.ReadInt32LittleEndian(inner.Get(KeePassHeader.InnerCipher)), inner.Get(KeePassHeader.InnerKey));
        return new KeePassContent(Reveal(content.AsMemory(inner.Size), cipher), files);
    }

    private static KeePassContent OpenVersion3(KeePassHeader header, ReadOnlyMemory<byte> body, byte[] transformed)
    {
        byte[] plaintext;
        try
        {
            plaintext = Decrypt(header, transformed, body.ToArray());
        }
        catch (CryptographicException)
        {
            throw new ImportException(ImportProblem.WrongPassword);
        }

        if (!plaintext.AsSpan().StartsWith(header.Get(KeePassHeader.StreamStart)))
        {
            throw new ImportException(ImportProblem.WrongPassword);
        }

        var blocks = ReadHashedBlocks(plaintext.AsMemory(HashSize));
        var content = header.IsCompressed ? Unzip(blocks) : blocks;
        var cipher = InnerCipher(BinaryPrimitives.ReadInt32LittleEndian(header.Get(KeePassHeader.StreamCipher)), header.Get(KeePassHeader.StreamKey));
        var document = Reveal(content, cipher);
        var files = document.Descendants("Binaries").Elements("Binary").ToDictionary(
            file => file.Attribute("ID")!.Value,
            file => file.Attribute("Compressed")?.Value == "True" ? Unzip(Convert.FromBase64String(file.Value)) : Convert.FromBase64String(file.Value));
        return new KeePassContent(document, files);
    }

    private static byte[] Decrypt(KeePassHeader header, byte[] transformed, byte[] ciphertext)
    {
        var key = SHA256.HashData([.. header.Get(KeePassHeader.Seed), .. transformed]);
        var cipher = new Guid(header.Get(KeePassHeader.Cipher), bigEndian: true);
        if (cipher == Aes)
        {
            using var aes = System.Security.Cryptography.Aes.Create();
            aes.Key = key;
            return aes.DecryptCbc(ciphertext, header.Get(KeePassHeader.Iv));
        }

        return cipher == ChaCha20
            ? Stream(new ChaCha7539Engine(), key, header.Get(KeePassHeader.Iv), ciphertext)
            : throw new ImportException("This KeePass file uses Twofish. Change its encryption to AES or ChaCha20 in KeePass first.");
    }

    private static byte[] Stream(IStreamCipher engine, byte[] key, byte[] iv, byte[] input)
    {
        engine.Init(forEncryption: false, new ParametersWithIV(new KeyParameter(key), iv));
        var output = new byte[input.Length];
        engine.ProcessBytes(input, 0, input.Length, output, 0);
        return output;
    }

    private static byte[] BlockKey(byte[] hmacBase, ulong index)
    {
        var number = new byte[sizeof(ulong)];
        BinaryPrimitives.WriteUInt64LittleEndian(number, index);
        return SHA512.HashData([.. number, .. hmacBase]);
    }

    private static byte[] ReadHmacBlocks(ReadOnlyMemory<byte> body, byte[] hmacBase)
    {
        using var content = new MemoryStream();
        var number = new byte[sizeof(ulong)];
        ulong index = 0;
        while (true)
        {
            var expected = body.Span[..HashSize];
            var size = BinaryPrimitives.ReadInt32LittleEndian(body.Span[HashSize..]);
            var signed = body.Span.Slice(HashSize, sizeof(int) + size);
            BinaryPrimitives.WriteUInt64LittleEndian(number, index);
            if (!CryptographicOperations.FixedTimeEquals(HMACSHA256.HashData(BlockKey(hmacBase, index), (byte[])[.. number, .. signed]), expected))
            {
                throw new InvalidDataException("A block of the KeePass file is damaged.");
            }

            if (size == 0)
            {
                return content.ToArray();
            }

            content.Write(signed[sizeof(int)..]);
            body = body[(HashSize + signed.Length)..];
            index++;
        }
    }

    private static byte[] ReadHashedBlocks(ReadOnlyMemory<byte> body)
    {
        using var content = new MemoryStream();
        while (true)
        {
            var hash = body.Span.Slice(sizeof(int), HashSize);
            var size = BinaryPrimitives.ReadInt32LittleEndian(body.Span[(sizeof(int) + HashSize)..]);
            if (size == 0)
            {
                return content.ToArray();
            }

            var block = body.Span.Slice((2 * sizeof(int)) + HashSize, size);
            if (!SHA256.HashData(block).AsSpan().SequenceEqual(hash))
            {
                throw new InvalidDataException("A block of the KeePass file is damaged.");
            }

            content.Write(block);
            body = body[((2 * sizeof(int)) + HashSize + size)..];
        }
    }

    private static byte[] Unzip(byte[] compressed)
    {
        using var source = new GZipStream(new MemoryStream(compressed), CompressionMode.Decompress);
        using var target = new MemoryStream();
        var buffer = new byte[81920];
        while (source.Read(buffer) is var count and > 0)
        {
            target.Write(buffer, 0, count);
            if (target.Length > LargestContent)
            {
                throw new InvalidDataException("The KeePass file unpacks to more than it should.");
            }
        }

        return target.ToArray();
    }

    private static IStreamCipher InnerCipher(int id, byte[] key)
    {
        const int Salsa = 2;
        const int ChaCha = 3;
        IStreamCipher engine;
        switch (id)
        {
            case Salsa:
                engine = new Salsa20Engine();
                engine.Init(forEncryption: false, new ParametersWithIV(new KeyParameter(SHA256.HashData(key)), [0xE8, 0x30, 0x09, 0x4B, 0x97, 0x20, 0x5D, 0x2A]));
                return engine;
            case ChaCha:
                var hash = SHA512.HashData(key);
                engine = new ChaCha7539Engine();
                engine.Init(forEncryption: false, new ParametersWithIV(new KeyParameter(hash, 0, 32), hash, 32, 12));
                return engine;
            default:
                throw new InvalidDataException("Unknown inner encryption.");
        }
    }

    // One key stream runs through all protected values, so they have to be decrypted in the order of the document.
    private static XDocument Reveal(ReadOnlyMemory<byte> xml, IStreamCipher cipher)
    {
        using var reader = XmlReader.Create(new MemoryStream(xml.ToArray()), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit });
        var document = XDocument.Load(reader);
        foreach (var value in document.Descendants().Where(element => element.Attribute("Protected")?.Value == "True"))
        {
            var bytes = Convert.FromBase64String(value.Value);
            cipher.ProcessBytes(bytes, 0, bytes.Length, bytes, 0);
            value.Value = Encoding.UTF8.GetString(bytes);
        }

        return document;
    }
}
