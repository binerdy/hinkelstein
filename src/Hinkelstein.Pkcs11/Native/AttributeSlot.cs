using System.Runtime.InteropServices;

namespace Hinkelstein.Pkcs11.Native;

[StructLayout(LayoutKind.Sequential, Pack = Packing.Size)]
internal unsafe struct AttributeSlot
{
    public CULong Type;
    public byte* Value;
    public CULong Length;

    public readonly ReadOnlySpan<byte> Content => new(this.Value, checked((int)this.Length.Value));
}
