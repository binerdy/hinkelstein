using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Hinkelstein.Core.Foundation.Cryptography;
using Hinkelstein.Core.Foundation.SecurityKeys;

namespace Hinkelstein.Desktop.Windows;

// Windows lets only its own dialog talk to security keys, which also means the PIN never passes through Hinkelstein.
internal sealed class WindowsSecurityKey(Func<nint> window) : ISecurityKey
{
    private const uint TimeoutMilliseconds = 120_000;
    private const int EdDsa = -8;
    private const int Es256 = -7;

    public static bool IsSupported =>
        OperatingSystem.IsWindows()
        && NativeLibrary.TryLoad("webauthn.dll", out _)
        && WebAuthn.WebAuthNGetApiVersionNumber() >= WebAuthn.RequiredApiVersion;

    public Task<ReadOnlyMemory<byte>> CreateCredentialAsync(
        string userName, IReadOnlyList<ReadOnlyMemory<byte>> alreadyEnrolled, CancellationToken cancellation)
    {
        var owner = window();
        return RunAsync(id => Create(owner, userName, alreadyEnrolled, id), cancellation);
    }

    public Task<SecurityKeySecret> DeriveSecretAsync(
        IReadOnlyList<ReadOnlyMemory<byte>> credentials, ReadOnlyMemory<byte> salt, CancellationToken cancellation)
    {
        var owner = window();
        return RunAsync(id => Derive(owner, credentials, salt, id), cancellation);
    }

    private static async Task<T> RunAsync<T>(Func<Guid, T> work, CancellationToken cancellation)
    {
        Check(WebAuthn.WebAuthNGetCancellationId(out var id));
        await using var registration = cancellation.Register(() => _ = WebAuthn.WebAuthNCancelCurrentOperation(id));
        return await Task.Run(() => work(id), CancellationToken.None).ConfigureAwait(false);
    }

    private static unsafe ReadOnlyMemory<byte> Create(
        nint owner, string userName, IReadOnlyList<ReadOnlyMemory<byte>> alreadyEnrolled, Guid cancellationId)
    {
        var userId = RandomNumberGenerator.GetBytes(16);
        var clientJson = ClientJson("webauthn.create");
        var yes = 1;
        using var excluded = new NativeCredentialList(alreadyEnrolled);
        fixed (char* rpId = RelyingParty.Id, rpName = RelyingParty.Name, name = userName, type = WebAuthn.PublicKey, hash = WebAuthn.Sha256, hmacSecret = "hmac-secret")
        {
            fixed (byte* userIdPointer = userId, json = clientJson)
            {
                var rp = new WebAuthn.RpEntity { Version = 1, Id = rpId, Name = rpName };
                var user = new WebAuthn.UserEntity { Version = 1, IdLength = (uint)userId.Length, Id = userIdPointer, Name = name, DisplayName = name };
                var clientData = new WebAuthn.ClientData { Version = 1, JsonLength = (uint)clientJson.Length, Json = json, HashAlgorithm = hash };
                var algorithms = stackalloc WebAuthn.CoseParameter[]
                {
                    new() { Version = 1, CredentialType = type, Algorithm = EdDsa },
                    new() { Version = 1, CredentialType = type, Algorithm = Es256 },
                };
                var parameters = new WebAuthn.CoseParameters { Count = 2, Items = algorithms };
                var extension = new WebAuthn.Extension { Identifier = hmacSecret, Length = sizeof(int), Value = &yes };
                var excludedList = excluded.List;
                var options = new WebAuthn.MakeCredentialOptions
                {
                    Version = 4,
                    TimeoutMilliseconds = TimeoutMilliseconds,
                    Extensions = new WebAuthn.Extensions { Count = 1, Items = &extension },
                    Attachment = WebAuthn.CrossPlatform,
                    UserVerification = WebAuthn.UserVerificationRequired,
                    Attestation = WebAuthn.NoAttestation,
                    CancellationId = &cancellationId,
                    ExcludeCredentialList = &excludedList,
                };

                WebAuthn.CredentialAttestation* attestation = null;
                Check(WebAuthn.WebAuthNAuthenticatorMakeCredential(owner, &rp, &user, &parameters, &clientData, &options, &attestation));
                try
                {
                    return new ReadOnlySpan<byte>(attestation->CredentialId, (int)attestation->CredentialIdLength).ToArray();
                }
                finally
                {
                    WebAuthn.WebAuthNFreeCredentialAttestation(attestation);
                }
            }
        }
    }

    private static unsafe SecurityKeySecret Derive(
        nint owner, IReadOnlyList<ReadOnlyMemory<byte>> credentials, ReadOnlyMemory<byte> salt, Guid cancellationId)
    {
        var clientJson = ClientJson("webauthn.get");
        using var allowed = new NativeCredentialList(credentials);
        fixed (char* hash = WebAuthn.Sha256)
        {
            fixed (byte* json = clientJson, saltPointer = salt.Span)
            {
                var clientData = new WebAuthn.ClientData { Version = 1, JsonLength = (uint)clientJson.Length, Json = json, HashAlgorithm = hash };
                var globalSalt = new WebAuthn.HmacSecretSalt { FirstLength = (uint)salt.Length, First = saltPointer };
                var salts = new WebAuthn.HmacSecretSaltValues { GlobalSalt = &globalSalt };
                var allowedList = allowed.List;
                var options = new WebAuthn.GetAssertionOptions
                {
                    Version = 6,
                    TimeoutMilliseconds = TimeoutMilliseconds,
                    Attachment = WebAuthn.CrossPlatform,
                    UserVerification = WebAuthn.UserVerificationRequired,
                    Flags = WebAuthn.RawHmacSecretSalts,
                    CancellationId = &cancellationId,
                    AllowCredentialList = &allowedList,
                    HmacSecretSaltValues = &salts,
                };

                WebAuthn.Assertion* assertion = null;
                Check(WebAuthn.WebAuthNAuthenticatorGetAssertion(owner, RelyingParty.Id, &clientData, &options, &assertion));
                try
                {
                    if (assertion->Version < 3 || assertion->HmacSecret is null || assertion->HmacSecret->FirstLength == 0)
                    {
                        throw new SecurityKeyException(SecurityKeyProblem.NotSupported);
                    }

                    return new SecurityKeySecret(
                        new ReadOnlySpan<byte>(assertion->Credential.Id, (int)assertion->Credential.IdLength).ToArray(),
                        SecretBytes.TakeOver(new Span<byte>(assertion->HmacSecret->First, (int)assertion->HmacSecret->FirstLength)),
                        assertion->Version >= 4 && assertion->UsedTransport == WebAuthn.TransportUsb ? PluggedYubiKey.ReadFirmware() : null);
                }
                finally
                {
                    WebAuthn.WebAuthNFreeAssertion(assertion);
                }
            }
        }
    }

    private static byte[] ClientJson(string type) =>
        System.Text.Encoding.UTF8.GetBytes(
            $$"""{"type":"{{type}}","challenge":"{{Convert.ToHexString(RandomNumberGenerator.GetBytes(32))}}","origin":"https://{{RelyingParty.Id}}"}""");

    private static void Check(int result)
    {
        if (result < 0)
        {
            throw (uint)result switch
            {
                0x800704C7 or 0x80090036 => new SecurityKeyException(SecurityKeyProblem.Cancelled),
                0x8009000F => new SecurityKeyException(SecurityKeyProblem.AlreadyEnrolled),
                0x80090011 or 0x80090035 => new SecurityKeyException(SecurityKeyProblem.NotEnrolled),
                0x80090029 => new SecurityKeyException(SecurityKeyProblem.NotSupported),
                _ => new SecurityKeyException($"Windows reported 0x{result:X8}."),
            };
        }
    }
}
