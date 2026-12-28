namespace Hinkelstein.Pkcs11.Native;

// The standard packs its structures without gaps on Windows only.
internal static class Packing
{
#if PACKED
    public const int Size = 1;

    public static bool HasGaps { get; }
#else
    public const int Size = 0;

    public static bool HasGaps { get; } = true;
#endif
}
