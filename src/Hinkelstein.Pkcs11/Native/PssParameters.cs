using System.Runtime.InteropServices;

namespace Hinkelstein.Pkcs11.Native;

[StructLayout(LayoutKind.Sequential, Pack = Packing.Size)]
internal struct PssParameters
{
    public CULong Hash;
    public CULong MaskGeneration;
    public CULong SaltLength;
}
