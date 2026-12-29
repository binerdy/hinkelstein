using System.Formats.Cbor;
using System.Security.Cryptography;

namespace Hinkelstein.Core.Foundation.SecurityKeys.Ctap;

internal static class CoseKey
{
    private const int KeyType = 1;
    private const int Algorithm = 3;
    private const int Curve = -1;
    private const int X = -2;
    private const int Y = -3;
    private const int EllipticCurve = 2;
    private const int EcdhWithHkdf256 = -25;
    private const int P256 = 1;

    public static void Write(CborWriter writer, ECParameters key, int algorithm = EcdhWithHkdf256)
    {
        writer.WriteStartMap(5);
        writer.WriteInt32(KeyType);
        writer.WriteInt32(EllipticCurve);
        writer.WriteInt32(Algorithm);
        writer.WriteInt32(algorithm);
        writer.WriteInt32(Curve);
        writer.WriteInt32(P256);
        writer.WriteInt32(X);
        writer.WriteByteString(key.Q.X!);
        writer.WriteInt32(Y);
        writer.WriteByteString(key.Q.Y!);
        writer.WriteEndMap();
    }

    public static ECParameters Read(CborReader reader)
    {
        byte[]? x = null;
        byte[]? y = null;
        reader.ReadStartMap();
        while (reader.PeekState() != CborReaderState.EndMap)
        {
            switch (reader.ReadInt32())
            {
                case X:
                    x = reader.ReadByteString();
                    break;
                case Y:
                    y = reader.ReadByteString();
                    break;
                default:
                    reader.SkipValue();
                    break;
            }
        }

        reader.ReadEndMap();
        return new ECParameters { Curve = ECCurve.NamedCurves.nistP256, Q = new ECPoint { X = x, Y = y } };
    }
}
