using System.Runtime.InteropServices;
using System.Text;
using Hinkelstein.Pkcs11.Functions;
using Hinkelstein.Pkcs11.Native;
using Hinkelstein.Pkcs11.Objects;

namespace Hinkelstein.Tests.Support;

// Uses our library the way a C program does, through its table of functions.
internal sealed unsafe class SigningProgram : IDisposable
{
    private const uint PrivateKey = 3;

    private readonly nint* functions;
    private readonly CULong session;

    public SigningProgram()
    {
        nint table;
        Check(((delegate* unmanaged<nint*, CULong>)&FunctionList.Get)(&table));
        this.functions = (nint*)(table + (Packing.HasGaps ? sizeof(nint) : 2));
        Check(((delegate* unmanaged<void*, CULong>)this.functions[0])(null));
        CULong opened;
        Check(((delegate* unmanaged<CULong, CULong, void*, void*, CULong*, CULong>)this.functions[12])(new CULong(1), new CULong(4), null, null, &opened));
        this.session = opened;
    }

    // Room for the longest variant of the structure.
    public string ReadTokenName()
    {
        var info = stackalloc byte[256];
        Check(((delegate* unmanaged<CULong, byte*, CULong>)this.functions[6])(new CULong(1), info));
        return Encoding.UTF8.GetString(info, 32).TrimEnd();
    }

    public ReturnValue LogIn() =>
        (ReturnValue)((delegate* unmanaged<CULong, CULong, byte*, CULong, CULong>)this.functions[18])(this.session, new CULong(1), null, default).Value;

    public IReadOnlyList<uint> FindPrivateKeys()
    {
        var kind = new CULong(PrivateKey);
        var template = new AttributeSlot { Type = new CULong((uint)AttributeType.Class), Value = (byte*)&kind, Length = new CULong((uint)sizeof(CULong)) };
        Check(((delegate* unmanaged<CULong, AttributeSlot*, CULong, CULong>)this.functions[26])(this.session, &template, new CULong(1)));
        var found = stackalloc CULong[10];
        CULong count;
        Check(((delegate* unmanaged<CULong, CULong*, CULong, CULong*, CULong>)this.functions[27])(this.session, found, new CULong(10), &count));
        Check(((delegate* unmanaged<CULong, CULong>)this.functions[28])(this.session));
        return [.. new Span<CULong>(found, (int)count.Value).ToArray().Select(handle => (uint)handle.Value)];
    }

    public (ReturnValue Result, byte[] Value) Read(uint handle, AttributeType type)
    {
        var slot = new AttributeSlot { Type = new CULong((uint)type) };
        var read = (delegate* unmanaged<CULong, CULong, AttributeSlot*, CULong, CULong>)this.functions[24];
        var result = (ReturnValue)read(this.session, new CULong(handle), &slot, new CULong(1)).Value;
        if (result != ReturnValue.Ok)
        {
            return (result, []);
        }

        var value = new byte[(int)slot.Length.Value];
        fixed (byte* target = value)
        {
            slot.Value = target;
            Check(read(this.session, new CULong(handle), &slot, new CULong(1)));
        }

        return (result, value);
    }

    public (ReturnValue Result, byte[] Signature) Sign(uint handle, uint mechanism, byte[] data, PssParameters? parameters = null)
    {
        var pss = parameters.GetValueOrDefault();
        var wanted = new NativeMechanism { Type = new CULong(mechanism) };
        if (parameters is not null)
        {
            wanted.Parameter = &pss;
            wanted.ParameterLength = new CULong((uint)sizeof(PssParameters));
        }

        var start = (ReturnValue)((delegate* unmanaged<CULong, NativeMechanism*, CULong, CULong>)this.functions[42])(this.session, &wanted, new CULong(handle)).Value;
        if (start != ReturnValue.Ok)
        {
            return (start, []);
        }

        var sign = (delegate* unmanaged<CULong, byte*, CULong, byte*, CULong*, CULong>)this.functions[43];
        fixed (byte* source = data)
        {
            CULong length;
            Check(sign(this.session, source, new CULong((uint)data.Length), null, &length));
            var signature = new byte[(int)length.Value];
            fixed (byte* target = signature)
            {
                return ((ReturnValue)sign(this.session, source, new CULong((uint)data.Length), target, &length).Value, signature);
            }
        }
    }

    public void Dispose() => Check(((delegate* unmanaged<void*, CULong>)this.functions[1])(null));

    private static void Check(CULong result) => Assert.Equal(ReturnValue.Ok, (ReturnValue)result.Value);
}
