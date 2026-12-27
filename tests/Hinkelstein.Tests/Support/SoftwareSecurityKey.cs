using System.Formats.Cbor;
using System.Security.Cryptography;
using System.Text;
using Hinkelstein.Core.Foundation.SecurityKeys.Ctap;

namespace Hinkelstein.Tests.Support;

// Plays the part of a YubiKey at the level of CTAP2 messages, written against the specification rather than against our client.
internal sealed class SoftwareSecurityKey(int pinProtocol, string pin) : ICtapTransport, ICtapConnector
{
    private readonly Dictionary<string, byte[]> secrets = [];
    private readonly byte[] pinToken = RandomNumberGenerator.GetBytes(32);
    private readonly ECDiffieHellman agreementKey = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);

    public int Attempts { get; private set; } = 8;

    public string? Firmware => "5.2.7";

    public Task<T> WithKeyAsync<T>(Func<ICtapTransport, Task<T>> work, CancellationToken cancellation) => work(this);

    public Task<byte[]> ExchangeAsync(ReadOnlyMemory<byte> command, CancellationToken cancellation)
    {
        var request = command.Length > 1 ? Parse(new CborReader(command[1..], CborConformanceMode.Ctap2Canonical)) : null;
        return Task.FromResult(command.Span[0] switch
        {
            0x04 => this.GetInfo(),
            0x06 => this.ClientPin((Dictionary<object, object>)request!),
            0x01 => this.MakeCredential((Dictionary<object, object>)request!),
            0x02 => this.GetAssertion((Dictionary<object, object>)request!),
            _ => [0x01],
        });
    }

    private static object Parse(CborReader reader)
    {
        switch (reader.PeekState())
        {
            case CborReaderState.UnsignedInteger or CborReaderState.NegativeInteger:
                return reader.ReadInt32();
            case CborReaderState.ByteString:
                return reader.ReadByteString();
            case CborReaderState.TextString:
                return reader.ReadTextString();
            case CborReaderState.Boolean:
                return reader.ReadBoolean();
            case CborReaderState.StartArray:
                var list = new List<object>();
                reader.ReadStartArray();
                while (reader.PeekState() != CborReaderState.EndArray)
                {
                    list.Add(Parse(reader));
                }

                reader.ReadEndArray();
                return list;
            default:
                var map = new Dictionary<object, object>();
                reader.ReadStartMap();
                while (reader.PeekState() != CborReaderState.EndMap)
                {
                    map[Parse(reader)] = Parse(reader);
                }

                reader.ReadEndMap();
                return map;
        }
    }

    private static byte[] Answer(Action<CborWriter> write)
    {
        var writer = new CborWriter(CborConformanceMode.Ctap2Canonical);
        write(writer);
        return [0x00, .. writer.Encode()];
    }

    private byte[] GetInfo() => Answer(writer =>
    {
        writer.WriteStartMap(5);
        writer.WriteInt32(1);
        writer.WriteStartArray(1);
        writer.WriteTextString("FIDO_2_0");
        writer.WriteEndArray();
        writer.WriteInt32(2);
        writer.WriteStartArray(1);
        writer.WriteTextString("hmac-secret");
        writer.WriteEndArray();
        writer.WriteInt32(3);
        writer.WriteByteString(new byte[16]);
        writer.WriteInt32(4);
        writer.WriteStartMap(2);
        writer.WriteTextString("clientPin");
        writer.WriteBoolean(true);
        writer.WriteTextString("pinUvAuthToken");
        writer.WriteBoolean(pinProtocol == 2);
        writer.WriteEndMap();
        writer.WriteInt32(6);
        writer.WriteStartArray(1);
        writer.WriteInt32(pinProtocol);
        writer.WriteEndArray();
        writer.WriteEndMap();
    });

    private byte[] ClientPin(Dictionary<object, object> request)
    {
        switch ((int)request[2])
        {
            case 1:
                return Answer(writer =>
                {
                    writer.WriteStartMap(1);
                    writer.WriteInt32(3);
                    writer.WriteInt32(this.Attempts);
                    writer.WriteEndMap();
                });
            case 2:
                return Answer(writer =>
                {
                    writer.WriteStartMap(1);
                    writer.WriteInt32(1);
                    CoseKey.Write(writer, this.agreementKey.ExportParameters(includePrivateParameters: false));
                    writer.WriteEndMap();
                });
            default:
                var (_, aesKey) = this.Agree(request[3]);
                var expected = SHA256.HashData(Encoding.UTF8.GetBytes(pin))[..16];
                if (!this.Decrypt(aesKey, (byte[])request[6]).AsSpan().SequenceEqual(expected))
                {
                    this.Attempts--;
                    return [0x31];
                }

                return Answer(writer =>
                {
                    writer.WriteStartMap(1);
                    writer.WriteInt32(2);
                    writer.WriteByteString(this.Encrypt(aesKey, this.pinToken));
                    writer.WriteEndMap();
                });
        }
    }

    private byte[] MakeCredential(Dictionary<object, object> request)
    {
        var excluded = ((List<object>)request[5]).Select(item => (byte[])((Dictionary<object, object>)item)["id"]);
        if (excluded.Any(id => this.secrets.ContainsKey(Convert.ToHexString(id))))
        {
            return [0x19];
        }

        if (!this.IsAuthorized((byte[])request[1], (byte[])request[8]) || !(bool)((Dictionary<object, object>)request[6])["hmac-secret"])
        {
            return [0x33];
        }

        var credential = RandomNumberGenerator.GetBytes(48);
        this.secrets[Convert.ToHexString(credential)] = RandomNumberGenerator.GetBytes(32);
        byte[] data = [.. new byte[32], 0xC5, 0, 0, 0, 1, .. new byte[16], 0, 48, .. credential, 0xA0];
        return Answer(writer =>
        {
            writer.WriteStartMap(2);
            writer.WriteInt32(1);
            writer.WriteTextString("packed");
            writer.WriteInt32(2);
            writer.WriteByteString(data);
            writer.WriteEndMap();
        });
    }

    private byte[] GetAssertion(Dictionary<object, object> request)
    {
        var credential = ((List<object>)request[3])
            .Select(item => (byte[])((Dictionary<object, object>)item)["id"])
            .FirstOrDefault(id => this.secrets.ContainsKey(Convert.ToHexString(id)));
        if (credential is null)
        {
            return [0x2E];
        }

        var input = (Dictionary<object, object>)((Dictionary<object, object>)request[4])["hmac-secret"];
        var (hmacKey, aesKey) = this.Agree(input[1]);
        if (!this.IsAuthorized((byte[])request[2], (byte[])request[6]) || !this.Tag(hmacKey, (byte[])input[2]).AsSpan().SequenceEqual((byte[])input[3]))
        {
            return [0x33];
        }

        var secret = HMACSHA256.HashData(this.secrets[Convert.ToHexString(credential)], this.Decrypt(aesKey, (byte[])input[2]));
        var extensions = Answer(writer =>
        {
            writer.WriteStartMap(1);
            writer.WriteTextString("hmac-secret");
            writer.WriteByteString(this.Encrypt(aesKey, secret));
            writer.WriteEndMap();
        })[1..];
        return Answer(writer =>
        {
            writer.WriteStartMap(2);
            writer.WriteInt32(1);
            writer.WriteStartMap(2);
            writer.WriteTextString("id");
            writer.WriteByteString(credential);
            writer.WriteTextString("type");
            writer.WriteTextString("public-key");
            writer.WriteEndMap();
            writer.WriteInt32(2);
            writer.WriteByteString([.. new byte[32], 0x85, 0, 0, 0, 2, .. extensions]);
            writer.WriteEndMap();
        });
    }

    private bool IsAuthorized(byte[] challenge, byte[] tag) => this.Tag(this.pinToken, challenge).AsSpan().SequenceEqual(tag);

    private byte[] Tag(byte[] key, byte[] message)
    {
        var tag = HMACSHA256.HashData(key, message);
        return pinProtocol == 1 ? tag[..16] : tag;
    }

    private (byte[] HmacKey, byte[] AesKey) Agree(object coseKey)
    {
        var key = (Dictionary<object, object>)coseKey;
        using var theirs = ECDiffieHellman.Create(new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256,
            Q = new ECPoint { X = (byte[])key[-2], Y = (byte[])key[-3] },
        });
        var shared = this.agreementKey.DeriveRawSecretAgreement(theirs.PublicKey);
        return pinProtocol == 1
            ? (SHA256.HashData(shared), SHA256.HashData(shared))
            : (HKDF.DeriveKey(HashAlgorithmName.SHA256, shared, 32, new byte[32], "CTAP2 HMAC key"u8.ToArray()),
               HKDF.DeriveKey(HashAlgorithmName.SHA256, shared, 32, new byte[32], "CTAP2 AES key"u8.ToArray()));
    }

    private byte[] Encrypt(byte[] key, byte[] plaintext)
    {
        using var aes = Aes.Create();
        aes.Key = key;
        var iv = pinProtocol == 1 ? new byte[16] : RandomNumberGenerator.GetBytes(16);
        var ciphertext = aes.EncryptCbc(plaintext, iv, PaddingMode.None);
        return pinProtocol == 1 ? ciphertext : [.. iv, .. ciphertext];
    }

    private byte[] Decrypt(byte[] key, byte[] ciphertext)
    {
        using var aes = Aes.Create();
        aes.Key = key;
        return pinProtocol == 1
            ? aes.DecryptCbc(ciphertext, new byte[16], PaddingMode.None)
            : aes.DecryptCbc(ciphertext.AsSpan(16), ciphertext.AsSpan(0, 16), PaddingMode.None);
    }
}
