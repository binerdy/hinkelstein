using System.Runtime.InteropServices;

namespace Hinkelstein.Desktop.Windows;

internal sealed unsafe class NativeCredentialList : IDisposable
{
    private readonly nint type = Marshal.StringToHGlobalUni(WebAuthn.PublicKey);
    private readonly WebAuthn.CredentialEx* items;
    private readonly WebAuthn.CredentialEx** pointers;
    private readonly int count;

    public NativeCredentialList(IReadOnlyList<ReadOnlyMemory<byte>> ids)
    {
        this.count = ids.Count;
        this.items = (WebAuthn.CredentialEx*)NativeMemory.AllocZeroed((nuint)Math.Max(ids.Count, 1), (nuint)sizeof(WebAuthn.CredentialEx));
        this.pointers = (WebAuthn.CredentialEx**)NativeMemory.AllocZeroed((nuint)Math.Max(ids.Count, 1), (nuint)sizeof(nint));
        for (var index = 0; index < ids.Count; index++)
        {
            var id = (byte*)NativeMemory.Alloc((nuint)ids[index].Length);
            ids[index].Span.CopyTo(new Span<byte>(id, ids[index].Length));
            this.items[index] = new WebAuthn.CredentialEx
            {
                Version = 1,
                IdLength = (uint)ids[index].Length,
                Id = id,
                CredentialType = (char*)this.type,
                Transports = WebAuthn.AllTransports,
            };
            this.pointers[index] = this.items + index;
        }
    }

    public WebAuthn.CredentialList List => new() { Count = (uint)this.count, Items = this.pointers };

    public void Dispose()
    {
        for (var index = 0; index < this.count; index++)
        {
            NativeMemory.Free(this.items[index].Id);
        }

        NativeMemory.Free(this.items);
        NativeMemory.Free(this.pointers);
        Marshal.FreeHGlobal(this.type);
    }
}
