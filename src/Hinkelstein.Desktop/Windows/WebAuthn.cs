using System.Runtime.InteropServices;

namespace Hinkelstein.Desktop.Windows;

// The parts of webauthn.h we need. Names follow the header, so both can be compared line by line.
internal static partial class WebAuthn
{
    public const uint RequiredApiVersion = 4;
    public const uint CrossPlatform = 2;
    public const uint UserVerificationRequired = 1;
    public const uint NoAttestation = 1;
    public const uint AllTransports = 0;
    public const uint RawHmacSecretSalts = 0x00100000;
    public const uint TransportUsb = 1;
    public const string PublicKey = "public-key";
    public const string Sha256 = "SHA-256";

    [LibraryImport("webauthn.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static partial uint WebAuthNGetApiVersionNumber();

    [LibraryImport("webauthn.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static unsafe partial int WebAuthNAuthenticatorMakeCredential(
        nint window, RpEntity* rp, UserEntity* user, CoseParameters* algorithms, ClientData* clientData, MakeCredentialOptions* options, CredentialAttestation** attestation);

    [LibraryImport("webauthn.dll", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static unsafe partial int WebAuthNAuthenticatorGetAssertion(
        nint window, string rpId, ClientData* clientData, GetAssertionOptions* options, Assertion** assertion);

    [LibraryImport("webauthn.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static unsafe partial void WebAuthNFreeCredentialAttestation(CredentialAttestation* attestation);

    [LibraryImport("webauthn.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static unsafe partial void WebAuthNFreeAssertion(Assertion* assertion);

    [LibraryImport("webauthn.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static partial int WebAuthNGetCancellationId(out Guid id);

    [LibraryImport("webauthn.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static partial int WebAuthNCancelCurrentOperation(in Guid id);

    [StructLayout(LayoutKind.Sequential)]
    public unsafe struct RpEntity
    {
        public uint Version;
        public char* Id;
        public char* Name;
        public char* Icon;
    }

    [StructLayout(LayoutKind.Sequential)]
    public unsafe struct UserEntity
    {
        public uint Version;
        public uint IdLength;
        public byte* Id;
        public char* Name;
        public char* Icon;
        public char* DisplayName;
    }

    [StructLayout(LayoutKind.Sequential)]
    public unsafe struct ClientData
    {
        public uint Version;
        public uint JsonLength;
        public byte* Json;
        public char* HashAlgorithm;
    }

    [StructLayout(LayoutKind.Sequential)]
    public unsafe struct CoseParameter
    {
        public uint Version;
        public char* CredentialType;
        public int Algorithm;
    }

    [StructLayout(LayoutKind.Sequential)]
    public unsafe struct CoseParameters
    {
        public uint Count;
        public CoseParameter* Items;
    }

    [StructLayout(LayoutKind.Sequential)]
    public unsafe struct Credential
    {
        public uint Version;
        public uint IdLength;
        public byte* Id;
        public char* CredentialType;
    }

    [StructLayout(LayoutKind.Sequential)]
    public unsafe struct Credentials
    {
        public uint Count;
        public Credential* Items;
    }

    [StructLayout(LayoutKind.Sequential)]
    public unsafe struct CredentialEx
    {
        public uint Version;
        public uint IdLength;
        public byte* Id;
        public char* CredentialType;
        public uint Transports;
    }

    [StructLayout(LayoutKind.Sequential)]
    public unsafe struct CredentialList
    {
        public uint Count;
        public CredentialEx** Items;
    }

    [StructLayout(LayoutKind.Sequential)]
    public unsafe struct Extension
    {
        public char* Identifier;
        public uint Length;
        public void* Value;
    }

    [StructLayout(LayoutKind.Sequential)]
    public unsafe struct Extensions
    {
        public uint Count;
        public Extension* Items;
    }

    [StructLayout(LayoutKind.Sequential)]
    public unsafe struct MakeCredentialOptions
    {
        public uint Version;
        public uint TimeoutMilliseconds;
        public Credentials CredentialList;
        public Extensions Extensions;
        public uint Attachment;
        public int RequireResidentKey;
        public uint UserVerification;
        public uint Attestation;
        public uint Flags;
        public Guid* CancellationId;
        public CredentialList* ExcludeCredentialList;
        public uint EnterpriseAttestation;
        public uint LargeBlobSupport;
        public int PreferResidentKey;
    }

    [StructLayout(LayoutKind.Sequential)]
    public unsafe struct HmacSecretSalt
    {
        public uint FirstLength;
        public byte* First;
        public uint SecondLength;
        public byte* Second;
    }

    [StructLayout(LayoutKind.Sequential)]
    public unsafe struct HmacSecretSaltValues
    {
        public HmacSecretSalt* GlobalSalt;
        public uint SaltListCount;
        public void* SaltList;
    }

    [StructLayout(LayoutKind.Sequential)]
    public unsafe struct GetAssertionOptions
    {
        public uint Version;
        public uint TimeoutMilliseconds;
        public Credentials CredentialList;
        public Extensions Extensions;
        public uint Attachment;
        public uint UserVerification;
        public uint Flags;
        public char* U2fAppId;
        public int* U2fAppIdUsed;
        public Guid* CancellationId;
        public CredentialList* AllowCredentialList;
        public uint LargeBlobOperation;
        public uint LargeBlobLength;
        public byte* LargeBlob;
        public HmacSecretSaltValues* HmacSecretSaltValues;
        public int BrowserInPrivateMode;
    }

    [StructLayout(LayoutKind.Sequential)]
    public unsafe struct CredentialAttestation
    {
        public uint Version;
        public char* Format;
        public uint AuthenticatorDataLength;
        public byte* AuthenticatorData;
        public uint AttestationLength;
        public byte* Attestation;
        public uint DecodeType;
        public void* Decoded;
        public uint ObjectLength;
        public byte* Object;
        public uint CredentialIdLength;
        public byte* CredentialId;
        public Extensions Extensions;
    }

    [StructLayout(LayoutKind.Sequential)]
    public unsafe struct Assertion
    {
        public uint Version;
        public uint AuthenticatorDataLength;
        public byte* AuthenticatorData;
        public uint SignatureLength;
        public byte* Signature;
        public Credential Credential;
        public uint UserIdLength;
        public byte* UserId;
        public Extensions Extensions;
        public uint LargeBlobLength;
        public byte* LargeBlob;
        public uint LargeBlobStatus;
        public HmacSecretSalt* HmacSecret;
        public uint UsedTransport;
    }
}
