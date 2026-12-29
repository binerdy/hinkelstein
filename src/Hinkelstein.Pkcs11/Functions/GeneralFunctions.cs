using System.Reflection;
using System.Runtime.InteropServices;
using Hinkelstein.Pkcs11.Native;
using Hinkelstein.Pkcs11.Signing;

namespace Hinkelstein.Pkcs11.Functions;

internal static unsafe class GeneralFunctions
{
    private const string Maker = "binerdy";
    private const string Product = "Hinkelstein";
    private const uint OnlySlot = 1;
    private const uint IsPresent = 0x1;
    private const uint CanSign = 0x800;

    // Read-only, wants a login, and asks for the PIN on its own.
    private const uint TokenFlags = 0x2 | 0x4 | 0x8 | 0x100 | 0x400;

    private static (byte Major, byte Minor) Version =>
        Assembly.GetExecutingAssembly().GetName().Version is { } version ? ((byte)(version.Major % 100), (byte)(version.Minor / 100)) : ((byte)0, (byte)0);

    [UnmanagedCallersOnly]
    public static CULong Initialize(void* arguments) => Library.Open();

    [UnmanagedCallersOnly]
    public static CULong Finish(void* reserved) => Library.Close();

    [UnmanagedCallersOnly]
    public static CULong GetInfo(byte* info) => Library.Answer(() =>
    {
        _ = Library.Token;
        var (major, minor) = Version;
        new StructWriter(info).Version(2, 40).Text(Maker, 32).Number(0).Text(Product, 32).Version(major, minor);
    });

    [UnmanagedCallersOnly]
    public static CULong GetSlotList(byte isPresent, CULong* slots, CULong* count) => Library.Answer(() =>
    {
        _ = Library.Token;
        if (Library.Fits(slots, count, 1))
        {
            slots[0] = new CULong(OnlySlot);
        }
    });

    [UnmanagedCallersOnly]
    public static CULong GetSlotInfo(CULong slot, byte* info) => Library.Answer(() =>
    {
        Check(slot);
        new StructWriter(info).Text(Product, 64).Text(Maker, 32).Number(IsPresent).Version(1, 0).Version(1, 0);
    });

    [UnmanagedCallersOnly]
    public static CULong GetTokenInfo(CULong slot, byte* info) => Library.Answer(() =>
    {
        Check(slot);
        var unknown = Unavailable.Number.Value;
        new StructWriter(info).Text(Product, 32).Text(Maker, 32).Text("Vault", 16).Text("1", 16).Number(TokenFlags)
            .Number(0).Number(unknown).Number(0).Number(unknown)
            .Number(255).Number(0)
            .Number(unknown).Number(unknown).Number(unknown).Number(unknown)
            .Version(1, 0).Version(1, 0).Text(string.Empty, 16);
    });

    [UnmanagedCallersOnly]
    public static CULong GetMechanismList(CULong slot, CULong* mechanisms, CULong* count) => Library.Answer(() =>
    {
        Check(slot);
        if (Library.Fits(mechanisms, count, Mechanism.All.Count))
        {
            foreach (var (index, mechanism) in Mechanism.All.Index())
            {
                mechanisms[index] = new CULong(mechanism.Id);
            }
        }
    });

    [UnmanagedCallersOnly]
    public static CULong GetMechanismInfo(CULong slot, CULong type, byte* info) => Library.Answer(() =>
    {
        Check(slot);
        var mechanism = Mechanism.All.FirstOrDefault(known => known.Id == type.Value) ?? throw new Pkcs11Exception(ReturnValue.MechanismInvalid);
        new StructWriter(info).Number(mechanism.KeyBits.Smallest).Number(mechanism.KeyBits.Largest).Number(CanSign);
    });

    [UnmanagedCallersOnly]
    public static CULong NotSupported() => new((uint)ReturnValue.FunctionNotSupported);

    public static void Check(CULong slot)
    {
        _ = Library.Token;
        if (slot.Value != OnlySlot)
        {
            throw new Pkcs11Exception(ReturnValue.SlotInvalid);
        }
    }
}
