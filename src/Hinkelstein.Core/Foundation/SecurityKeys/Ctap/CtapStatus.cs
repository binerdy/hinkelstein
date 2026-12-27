namespace Hinkelstein.Core.Foundation.SecurityKeys.Ctap;

internal static class CtapStatus
{
    public const byte Ok = 0x00;
    public const byte CredentialExcluded = 0x19;
    public const byte OperationDenied = 0x27;
    public const byte KeepAliveCancelled = 0x2D;
    public const byte NoCredentials = 0x2E;
    public const byte PinInvalid = 0x31;
    public const byte PinBlocked = 0x32;
    public const byte PinAuthBlocked = 0x34;
    public const byte PinNotSet = 0x35;
}
