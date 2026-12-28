namespace Hinkelstein.Core.Shell.Signing;

// No keys at all means that the user refused; an empty list, that there is none with a certificate.
public sealed record SigningOffer(IReadOnlyList<OfferedKey>? Keys);
