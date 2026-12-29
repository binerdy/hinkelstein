using System.Runtime.InteropServices;
using Hinkelstein.Pkcs11.Native;

namespace Hinkelstein.Pkcs11.Functions;

// The one door into the library: a table with every function of PKCS#11 2.40, in the order of the standard.
internal static unsafe class FunctionList
{
    private static readonly nint Table = Build();

    [UnmanagedCallersOnly(EntryPoint = "C_GetFunctionList")]
    public static CULong Get(nint* list) => Fill(list);

    [UnmanagedCallersOnly]
    private static CULong GetAgain(nint* list) => Fill(list);

    private static CULong Fill(nint* list)
    {
        if (list is null)
        {
            return new CULong((uint)ReturnValue.ArgumentsBad);
        }

        *list = Table;
        return new CULong((uint)ReturnValue.Ok);
    }

    private static nint Build()
    {
        var none = (nint)(delegate* unmanaged<CULong>)&GeneralFunctions.NotSupported;
        ReadOnlySpan<nint> functions =
        [
            (nint)(delegate* unmanaged<void*, CULong>)&GeneralFunctions.Initialize,
            (nint)(delegate* unmanaged<void*, CULong>)&GeneralFunctions.Finish,
            (nint)(delegate* unmanaged<byte*, CULong>)&GeneralFunctions.GetInfo,
            (nint)(delegate* unmanaged<nint*, CULong>)&GetAgain,
            (nint)(delegate* unmanaged<byte, CULong*, CULong*, CULong>)&GeneralFunctions.GetSlotList,
            (nint)(delegate* unmanaged<CULong, byte*, CULong>)&GeneralFunctions.GetSlotInfo,
            (nint)(delegate* unmanaged<CULong, byte*, CULong>)&GeneralFunctions.GetTokenInfo,
            (nint)(delegate* unmanaged<CULong, CULong*, CULong*, CULong>)&GeneralFunctions.GetMechanismList,
            (nint)(delegate* unmanaged<CULong, CULong, byte*, CULong>)&GeneralFunctions.GetMechanismInfo,
            .. Enumerable.Repeat(none, 3), // C_InitToken to C_SetPIN
            (nint)(delegate* unmanaged<CULong, CULong, void*, void*, CULong*, CULong>)&SessionFunctions.Open,
            (nint)(delegate* unmanaged<CULong, CULong>)&SessionFunctions.Close,
            (nint)(delegate* unmanaged<CULong, CULong>)&SessionFunctions.CloseAll,
            (nint)(delegate* unmanaged<CULong, byte*, CULong>)&SessionFunctions.GetInfo,
            .. Enumerable.Repeat(none, 2), // C_GetOperationState, C_SetOperationState
            (nint)(delegate* unmanaged<CULong, CULong, byte*, CULong, CULong>)&SessionFunctions.LogIn,
            (nint)(delegate* unmanaged<CULong, CULong>)&SessionFunctions.LogOut,
            .. Enumerable.Repeat(none, 4), // C_CreateObject to C_GetObjectSize
            (nint)(delegate* unmanaged<CULong, CULong, AttributeSlot*, CULong, CULong>)&ObjectFunctions.GetAttributes,
            none, // C_SetAttributeValue
            (nint)(delegate* unmanaged<CULong, AttributeSlot*, CULong, CULong>)&ObjectFunctions.StartSearch,
            (nint)(delegate* unmanaged<CULong, CULong*, CULong, CULong*, CULong>)&ObjectFunctions.Search,
            (nint)(delegate* unmanaged<CULong, CULong>)&ObjectFunctions.EndSearch,
            .. Enumerable.Repeat(none, 13), // C_EncryptInit to C_DigestFinal
            (nint)(delegate* unmanaged<CULong, NativeMechanism*, CULong, CULong>)&SigningFunctions.Start,
            (nint)(delegate* unmanaged<CULong, byte*, CULong, byte*, CULong*, CULong>)&SigningFunctions.Sign,
            (nint)(delegate* unmanaged<CULong, byte*, CULong, CULong>)&SigningFunctions.Update,
            (nint)(delegate* unmanaged<CULong, byte*, CULong*, CULong>)&SigningFunctions.End,
            .. Enumerable.Repeat(none, 22), // C_SignRecoverInit to C_WaitForSlotEvent
        ];

        var start = Packing.HasGaps ? sizeof(nint) : 2;
        var table = (byte*)NativeMemory.AllocZeroed((nuint)(start + (functions.Length * sizeof(nint))));
        (table[0], table[1]) = (2, 40);
        functions.CopyTo(new Span<nint>(table + start, functions.Length));
        return (nint)table;
    }
}
