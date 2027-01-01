using System.Buffers.Text;

namespace Hinkelstein.Core.Passkeys;

// AuthenticationExtensionsClientInputsJSON of WebAuthn, as far as Hinkelstein knows it.
internal sealed record PasskeyExtensions(PasskeyExtensions.KeyWish? Prf)
{
    public bool IsReadable => this.Prf is null || new[] { this.Prf.Eval }.Concat(this.Prf.EvalByCredential?.Values ?? []).All(input => input?.IsReadable != false);

    public Input? InputFor(string passkey) => this.Prf?.EvalByCredential?.GetValueOrDefault(passkey) ?? this.Prf?.Eval;

    internal sealed record KeyWish(Input? Eval, IReadOnlyDictionary<string, Input>? EvalByCredential);

    internal sealed record Input(string? First, string? Second)
    {
        public bool IsReadable => this.First is not null && Base64Url.IsValid(this.First) && (this.Second is null || Base64Url.IsValid(this.Second));
    }
}
