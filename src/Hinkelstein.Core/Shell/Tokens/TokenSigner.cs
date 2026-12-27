using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Hinkelstein.Core.Foundation.Cryptography;
using Hinkelstein.Core.Passwords;
using Org.BouncyCastle.Crypto.Parameters;

namespace Hinkelstein.Core.Shell.Tokens;

// Signs JSON web tokens (RFC 7519), so a program gets a token that expires instead of the key that makes them.
internal static class TokenSigner
{
    private const int LongestLifetime = 60 * 60;

    // The JWT names on the left, what BouncyCastle calls them on the right.
    private static readonly Dictionary<string, string> Algorithms = new()
    {
        ["RS256"] = "SHA-256withRSA",
        ["RS384"] = "SHA-384withRSA",
        ["RS512"] = "SHA-512withRSA",
        ["PS256"] = "SHA-256withRSAandMGF1",
        ["PS384"] = "SHA-384withRSAandMGF1",
        ["PS512"] = "SHA-512withRSAandMGF1",
        ["ES256"] = "SHA-256withPLAIN-ECDSA",
        ["ES384"] = "SHA-384withPLAIN-ECDSA",
        ["ES512"] = "SHA-512withPLAIN-ECDSA",
        ["EdDSA"] = "Ed25519",
    };

    public static string Sign(PrivateKey key, TokenContent content, TimeProvider time)
    {
        var algorithm = ChooseAlgorithm(key, content.Algorithm);
        var header = new JsonObject { ["alg"] = algorithm, ["typ"] = "JWT" };
        if (!string.IsNullOrEmpty(content.KeyId))
        {
            header["kid"] = content.KeyId;
        }

        var signed = $"{Encode(header)}.{Encode(CreateClaims(content, time.GetUtcNow()))}";
        return $"{signed}.{Base64Url.EncodeToString(key.Sign(Algorithms[algorithm], Encoding.ASCII.GetBytes(signed)))}";
    }

    private static JsonObject CreateClaims(TokenContent content, DateTimeOffset now)
    {
        var claims = ReadClaims(content.Claims);
        Set(claims, "iss", content.Issuer);
        Set(claims, "sub", content.Subject);
        Set(claims, "aud", content.Audience);
        claims["iat"] = now.ToUnixTimeSeconds();
        claims["exp"] = now.ToUnixTimeSeconds() + Math.Clamp(content.LifetimeSeconds, 1, LongestLifetime);
        claims["jti"] = Database.NewId();
        return claims;
    }

    private static JsonObject ReadClaims(string? claims)
    {
        try
        {
            return string.IsNullOrWhiteSpace(claims) ? [] : JsonNode.Parse(claims)!.AsObject();
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            throw new ShellException(ShellProblem.Unreadable, "claims");
        }
    }

    private static void Set(JsonObject claims, string name, string? value)
    {
        if (!string.IsNullOrEmpty(value))
        {
            claims[name] = value;
        }
    }

    private static string ChooseAlgorithm(PrivateKey key, string? wish)
    {
        string[] possible = key.Key switch
        {
            RsaPrivateCrtKeyParameters => ["RS256", "RS384", "RS512", "PS256", "PS384", "PS512"],
            Ed25519PrivateKeyParameters => ["EdDSA"],
            _ => key.CurveBits switch
            {
                256 => ["ES256"],
                384 => ["ES384"],
                521 => ["ES512"],
                _ => throw new CryptographicException("This curve is not supported."),
            },
        };
        if (string.IsNullOrEmpty(wish))
        {
            return possible[0];
        }

        return possible.Contains(wish) ? wish : throw new CryptographicException($"This key cannot sign with {wish}.");
    }

    private static string Encode(JsonObject json) => Base64Url.EncodeToString(Encoding.UTF8.GetBytes(json.ToJsonString()));
}
