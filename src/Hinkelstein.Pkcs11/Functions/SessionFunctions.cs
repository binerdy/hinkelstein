using System.Runtime.InteropServices;
using Hinkelstein.Pkcs11.Native;

namespace Hinkelstein.Pkcs11.Functions;

internal static unsafe class SessionFunctions
{
    private const uint CanWrite = 0x2;
    private const uint IsSerial = 0x4;
    private const uint LoggedIn = 1;
    private const uint Writable = 2;

    [UnmanagedCallersOnly]
    public static CULong Open(CULong slot, CULong flags, void* application, void* notify, CULong* session) => Library.Answer(() =>
    {
        GeneralFunctions.Check(slot);
        *session = new CULong(Library.Token.OpenSession((flags.Value & CanWrite) != 0));
    });

    [UnmanagedCallersOnly]
    public static CULong Close(CULong session) => Library.Answer(() => Library.Token.CloseSession(Library.Handle(session)));

    [UnmanagedCallersOnly]
    public static CULong CloseAll(CULong slot) => Library.Answer(() =>
    {
        GeneralFunctions.Check(slot);
        Library.Token.CloseAllSessions();
    });

    [UnmanagedCallersOnly]
    public static CULong GetInfo(CULong session, byte* info) => Library.Answer(() =>
    {
        var canWrite = Library.Token[Library.Handle(session)].CanWrite;
        var state = Library.Token.IsOpen ? LoggedIn : 0;
        new StructWriter(info).Number(1).Number(canWrite ? state + Writable : state).Number(canWrite ? IsSerial | CanWrite : IsSerial).Number(0);
    });

    [UnmanagedCallersOnly]
    public static CULong LogIn(CULong session, CULong user, byte* pin, CULong pinLength) => Library.Answer(() =>
    {
        _ = Library.Token[Library.Handle(session)];
        Library.Token.LogIn();
    });

    [UnmanagedCallersOnly]
    public static CULong LogOut(CULong session) => Library.Answer(() =>
    {
        _ = Library.Token[Library.Handle(session)];
        Library.Token.LogOut();
    });
}
