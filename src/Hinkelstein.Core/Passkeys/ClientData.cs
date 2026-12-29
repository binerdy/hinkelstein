namespace Hinkelstein.Core.Passkeys;

// Tells the website which page it was that asked. The passkey signs it, which is what makes a stolen answer worthless elsewhere.
internal sealed record ClientData(string Type, string Challenge, string Origin, bool CrossOrigin);
