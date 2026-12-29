using System.Runtime.InteropServices;

namespace Hinkelstein.Pkcs11.Native;

// All bits set, in a number that has 4 bytes on Windows and 8 elsewhere.
internal static unsafe class Unavailable
{
    public static readonly CULong Number = new(sizeof(CULong) == sizeof(uint) ? uint.MaxValue : nuint.MaxValue);
}
