using System.Runtime.InteropServices;
using Hinkelstein.Pkcs11.Native;
using Hinkelstein.Pkcs11.Objects;

namespace Hinkelstein.Pkcs11.Functions;

internal static unsafe class ObjectFunctions
{
    [UnmanagedCallersOnly]
    public static CULong StartSearch(CULong session, AttributeSlot* template, CULong count) => Library.Answer(() =>
    {
        var current = Library.Token[Library.Handle(session)];
        if (current.Search is not null)
        {
            throw new Pkcs11Exception(ReturnValue.OperationActive);
        }

        current.Search = new Queue<uint>(Library.Token.Search(candidate => Matches(candidate, new ReadOnlySpan<AttributeSlot>(template, (int)count.Value))));
    });

    [UnmanagedCallersOnly]
    public static CULong Search(CULong session, CULong* objects, CULong most, CULong* count) => Library.Answer(() =>
    {
        var search = Library.Token[Library.Handle(session)].Search ?? throw new Pkcs11Exception(ReturnValue.OperationNotInitialized);
        uint found = 0;
        while (found < most.Value && search.TryDequeue(out var handle))
        {
            objects[found++] = new CULong(handle);
        }

        *count = new CULong(found);
    });

    [UnmanagedCallersOnly]
    public static CULong EndSearch(CULong session) => Library.Answer(() =>
    {
        var current = Library.Token[Library.Handle(session)];
        current.Search = current.Search is null ? throw new Pkcs11Exception(ReturnValue.OperationNotInitialized) : null;
    });

    // Every attribute gets an answer of its own, even if one of them fails.
    [UnmanagedCallersOnly]
    public static CULong GetAttributes(CULong session, CULong handle, AttributeSlot* template, CULong count) => Library.Answer(() =>
    {
        _ = Library.Token[Library.Handle(session)];
        var source = Library.Token.Find(Library.Handle(handle));
        var result = ReturnValue.Ok;
        for (var index = 0; index < (int)count.Value; index++)
        {
            var problem = Copy(source, template + index);
            if (problem != ReturnValue.Ok)
            {
                template[index].Length = Unavailable.Number;
                result = problem;
            }
        }

        if (result != ReturnValue.Ok)
        {
            throw new Pkcs11Exception(result);
        }
    });

    private static ReturnValue Copy(TokenObject source, AttributeSlot* target)
    {
        var type = (AttributeType)Library.Handle(target->Type);
        if (source.IsHidden(type))
        {
            return ReturnValue.AttributeSensitive;
        }

        if (source[type] is not { } value)
        {
            return ReturnValue.AttributeTypeInvalid;
        }

        if (target->Value is not null)
        {
            if (target->Length.Value < (uint)value.Length)
            {
                return ReturnValue.BufferTooSmall;
            }

            value.Span.CopyTo(new Span<byte>(target->Value, value.Length));
        }

        target->Length = new CULong((uint)value.Length);
        return ReturnValue.Ok;
    }

    private static bool Matches(TokenObject candidate, ReadOnlySpan<AttributeSlot> template)
    {
        foreach (var wanted in template)
        {
            if (candidate[(AttributeType)Library.Handle(wanted.Type)] is not { } value || !wanted.Content.SequenceEqual(value.Span))
            {
                return false;
            }
        }

        return true;
    }
}
