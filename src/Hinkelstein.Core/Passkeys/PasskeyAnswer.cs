namespace Hinkelstein.Core.Passkeys;

// RegistrationResponseJSON and AuthenticationResponseJSON of WebAuthn, which browsers and Android pass on as they are.
internal sealed record PasskeyAnswer(string Id, string RawId, string Type, string AuthenticatorAttachment, PasskeyAnswer.Content Response, PasskeyAnswer.Extensions ClientExtensionResults)
{
    internal sealed record Content(string ClientDataJSON, string AuthenticatorData)
    {
        public string? AttestationObject { get; init; }

        public IReadOnlyList<string>? Transports { get; init; }

        public string? PublicKey { get; init; }

        public long? PublicKeyAlgorithm { get; init; }

        public string? Signature { get; init; }

        public string? UserHandle { get; init; }
    }

    internal sealed record Extensions(PasskeyAnswer.Properties? CredProps, PasskeyAnswer.Secrets? Prf);

    internal sealed record Properties(bool Rk);

    internal sealed record Secrets(bool? Enabled, Keys? Results);

    internal sealed record Keys(string First, string? Second);
}
