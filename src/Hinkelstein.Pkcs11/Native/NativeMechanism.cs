using System.Runtime.InteropServices;

namespace Hinkelstein.Pkcs11.Native;

[StructLayout(LayoutKind.Sequential, Pack = Packing.Size)]
internal unsafe struct NativeMechanism
{
    public CULong Type;
    public void* Parameter;
    public CULong ParameterLength;
}
