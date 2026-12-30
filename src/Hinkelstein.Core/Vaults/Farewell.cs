using System.Text;
using Hinkelstein.Core.Foundation.Cryptography;
using Hinkelstein.Core.Foundation.Identity;

namespace Hinkelstein.Core.Vaults;

// Tells one of my devices to delete its copy. Keys names the lock made at the removal: a device that has it was linked again since.
internal sealed record Farewell(string Device, string Keys, ReadOnlyMemory<byte> Signature)
{
    private const string Context = "farewell";

    public static Farewell Sign(PersonIdentity person, string device, string keys) =>
        new(device, keys, person.Signing.Sign(Statement(device, keys), Context));

    public bool IsFor(Certificate me) =>
        this.Device == me.Device && HybridSigningKey.Verify(me.PersonKey.Span, Statement(this.Device, this.Keys), this.Signature.Span, Context);

    private static byte[] Statement(string device, string keys) => Encoding.UTF8.GetBytes($"{device}|{keys}");
}
