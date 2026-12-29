using System.Runtime.InteropServices;
using Hinkelstein.Core.Shell.Signing;
using Hinkelstein.Pkcs11.Native;
using Hinkelstein.Pkcs11.Signing;

namespace Hinkelstein.Pkcs11.Functions;

internal static unsafe class SigningFunctions
{
    [UnmanagedCallersOnly]
    public static CULong Start(CULong session, NativeMechanism* wanted, CULong handle) => Library.Answer(() =>
    {
        var current = Library.Token[Library.Handle(session)];
        if (wanted is null)
        {
            current.Operation = null;
            return;
        }

        if (current.Operation is not null)
        {
            throw new Pkcs11Exception(ReturnValue.OperationActive);
        }

        var mechanism = Mechanism.All.FirstOrDefault(known => known.Id == wanted->Type.Value) ?? throw new Pkcs11Exception(ReturnValue.MechanismInvalid);
        var key = Library.Token.Find(Library.Handle(handle)).Key ?? throw new Pkcs11Exception(ReturnValue.KeyHandleInvalid);
        current.Operation = key.Fits(mechanism.Scheme)
            ? new SigningOperation(key, mechanism, ReadParameters(mechanism, wanted))
            : throw new Pkcs11Exception(ReturnValue.KeyTypeInconsistent);
    });

    [UnmanagedCallersOnly]
    public static CULong Sign(CULong session, byte* data, CULong length, byte* signature, CULong* signatureLength) => Library.Answer(() =>
    {
        var current = Library.Token[Library.Handle(session)];
        var operation = OperationOf(current);
        if (Library.Fits(signature, signatureLength, operation.SignatureLength))
        {
            current.Operation = null;
            operation.Add(new ReadOnlySpan<byte>(data, checked((int)length.Value)));
            Finish(operation, signature, signatureLength);
        }
    });

    [UnmanagedCallersOnly]
    public static CULong Update(CULong session, byte* part, CULong length) => Library.Answer(() =>
        OperationOf(Library.Token[Library.Handle(session)]).Add(new ReadOnlySpan<byte>(part, checked((int)length.Value))));

    [UnmanagedCallersOnly]
    public static CULong End(CULong session, byte* signature, CULong* signatureLength) => Library.Answer(() =>
    {
        var current = Library.Token[Library.Handle(session)];
        var operation = OperationOf(current);
        if (Library.Fits(signature, signatureLength, operation.SignatureLength))
        {
            current.Operation = null;
            Finish(operation, signature, signatureLength);
        }
    });

    private static SigningOperation OperationOf(Session session) => session.Operation ?? throw new Pkcs11Exception(ReturnValue.OperationNotInitialized);

    private static void Finish(SigningOperation operation, byte* signature, CULong* signatureLength)
    {
        var result = Library.Token.Sign(operation.Finish());
        if (result.Length > operation.SignatureLength)
        {
            throw new Pkcs11Exception(ReturnValue.DeviceError);
        }

        result.CopyTo(new Span<byte>(signature, operation.SignatureLength));
        *signatureLength = new CULong((uint)result.Length);
    }

    // The app only makes PSS signatures with a salt as long as the hash, which is what everyone uses.
    private static HashKind? ReadParameters(Mechanism mechanism, NativeMechanism* wanted)
    {
        if (mechanism.Scheme != SignatureScheme.RsaPss)
        {
            return wanted->ParameterLength.Value == 0 || mechanism.Scheme != SignatureScheme.Ed25519 ? null : throw new Pkcs11Exception(ReturnValue.MechanismParameterInvalid);
        }

        if (wanted->Parameter is null || wanted->ParameterLength.Value != (uint)sizeof(PssParameters))
        {
            throw new Pkcs11Exception(ReturnValue.MechanismParameterInvalid);
        }

        var parameters = *(PssParameters*)wanted->Parameter;
        var hash = HashKind.OfId(Library.Handle(parameters.Hash));
        var isUsual = hash is not null && parameters.MaskGeneration.Value == hash.MaskGeneration && parameters.SaltLength.Value == (uint)hash.Length && (mechanism.Hash ?? hash) == hash;
        return isUsual ? hash : throw new Pkcs11Exception(ReturnValue.MechanismParameterInvalid);
    }
}
