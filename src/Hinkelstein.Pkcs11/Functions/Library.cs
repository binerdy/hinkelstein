using System.Runtime.InteropServices;
using Hinkelstein.Pkcs11.Native;

namespace Hinkelstein.Pkcs11.Functions;

// The state behind the functions. Programs may call from several threads, so one call at a time.
internal static class Library
{
    private static readonly Lock Gate = new();

    private static Token? token;

    public static Token Token => token ?? throw new Pkcs11Exception(ReturnValue.NotInitialized);

    public static CULong Open() => Answer(() => token = token is null ? new Token() : throw new Pkcs11Exception(ReturnValue.AlreadyInitialized));

    public static CULong Close() => Answer(() =>
    {
        Token.Dispose();
        token = null;
    });

    // An exception that leaves the library would end the program that uses it.
    public static CULong Answer(Action action)
    {
        lock (Gate)
        {
            try
            {
                action();
                return new CULong((uint)ReturnValue.Ok);
            }
            catch (Pkcs11Exception exception)
            {
                return new CULong((uint)exception.Reason);
            }
#pragma warning disable CA1031
            catch (Exception)
#pragma warning restore CA1031
            {
                return new CULong((uint)ReturnValue.GeneralError);
            }
        }
    }

    public static uint Handle(CULong value) => value.Value <= uint.MaxValue ? (uint)value.Value : uint.MaxValue;

    // A program asks for the length first, with an empty target, and then for the content.
    public static unsafe bool Fits(void* target, CULong* length, int needed)
    {
        var available = length->Value;
        *length = new CULong((uint)needed);
        return target is not null && (available >= (uint)needed ? true : throw new Pkcs11Exception(ReturnValue.BufferTooSmall));
    }
}
