using System.Runtime.InteropServices;
using System.Text;

namespace Hinkelstein.Pkcs11.Native;

// Fills the information structures of the standard field by field.
internal unsafe ref struct StructWriter(byte* target)
{
    private int position;

    public StructWriter Text(string text, int length)
    {
        var field = new Span<byte>(target + this.position, length);
        field.Fill((byte)' ');
        Encoding.UTF8.GetBytes(text, field);
        this.position += length;
        return this;
    }

    public StructWriter Number(nuint value)
    {
        if (Packing.HasGaps)
        {
            this.position = (this.position + sizeof(CULong) - 1) / sizeof(CULong) * sizeof(CULong);
        }

        *(CULong*)(target + this.position) = new CULong(value);
        this.position += sizeof(CULong);
        return this;
    }

    public StructWriter Version(byte major, byte minor)
    {
        target[this.position++] = major;
        target[this.position++] = minor;
        return this;
    }
}
