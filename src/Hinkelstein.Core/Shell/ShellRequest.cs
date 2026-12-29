using System.Text.Json.Serialization;

namespace Hinkelstein.Core.Shell;

// Purpose is what the asking program says about itself. Show it as a claim, not as a fact.
[JsonDerivedType(typeof(SecretRequest), "secrets")]
[JsonDerivedType(typeof(TokenRequest), "token")]
[JsonDerivedType(typeof(WebsiteRequest), "website")]
[JsonDerivedType(typeof(PasskeyRequest), "passkey")]
public abstract record ShellRequest(string Purpose);
