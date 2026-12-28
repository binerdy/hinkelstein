using System.Runtime.InteropServices;
using System.Text;

namespace Hinkelstein.Pkcs11.Objects;

// A certificate or key as programs see it: a set of attributes.
internal sealed class TokenObject
{
    private readonly Dictionary<AttributeType, byte[]> attributes = [];

    public SigningKey? Key { get; init; }

    public ReadOnlyMemory<byte>? this[AttributeType type] => this.attributes.TryGetValue(type, out var value) ? value : null;

    public TokenObject With(AttributeType type, byte[] value)
    {
        this.attributes[type] = value;
        return this;
    }

    public TokenObject With(AttributeType type, bool value) => this.With(type, [value ? (byte)1 : (byte)0]);

    public TokenObject With(AttributeType type, string value) => this.With(type, Encoding.UTF8.GetBytes(value));

    public TokenObject With(AttributeType type, uint value) => this.With(type, MemoryMarshal.AsBytes([new CULong(value)]).ToArray());

    public bool IsHidden(AttributeType type) =>
        this.Key is not null && type is AttributeType.Value or (>= AttributeType.PrivateExponent and <= AttributeType.LastPrivateFactor);
}
