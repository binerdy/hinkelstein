using System.Buffers.Binary;

namespace Hinkelstein.Core.Importing;

internal sealed record KeePassHeader(IReadOnlyList<(byte Id, byte[] Data)> Fields, int Size)
{
    public const byte Cipher = 2;
    public const byte Compression = 3;
    public const byte Seed = 4;
    public const byte TransformSeed = 5;
    public const byte TransformRounds = 6;
    public const byte Iv = 7;
    public const byte StreamKey = 8;
    public const byte StreamStart = 9;
    public const byte StreamCipher = 10;
    public const byte Kdf = 11;

    public const byte InnerCipher = 1;
    public const byte InnerKey = 2;
    public const byte InnerFile = 3;

    public bool IsCompressed => BinaryPrimitives.ReadInt32LittleEndian(this.Get(Compression)) == 1;

    public static KeePassHeader Read(ReadOnlyMemory<byte> data, int lengthSize)
    {
        var fields = new List<(byte, byte[])>();
        var position = 0;
        while (true)
        {
            var id = data.Span[position];
            var lengthBytes = data.Span[(position + 1)..];
            var length = lengthSize == sizeof(int)
                ? BinaryPrimitives.ReadInt32LittleEndian(lengthBytes)
                : BinaryPrimitives.ReadUInt16LittleEndian(lengthBytes);
            position += 1 + lengthSize;
            if (id == 0)
            {
                return new KeePassHeader(fields, position + length);
            }

            fields.Add((id, data.Slice(position, length).ToArray()));
            position += length;
        }
    }

    public byte[] Get(byte id) => this.Find(id) ?? throw new InvalidDataException($"The KeePass header lacks field {id}.");

    public byte[]? Find(byte id) => this.Fields.FirstOrDefault(field => field.Id == id).Data;
}
