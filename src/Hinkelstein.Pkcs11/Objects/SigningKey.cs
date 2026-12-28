using Hinkelstein.Core.Shell.Signing;
using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Security;

namespace Hinkelstein.Pkcs11.Objects;

internal sealed class SigningKey(OfferedKey offer)
{
    public string Id => offer.Id;

    public AsymmetricKeyParameter PublicKey { get; } = PublicKeyFactory.CreateKey(offer.PublicKey.ToArray());

    public int SignatureLength => this.PublicKey switch
    {
        RsaKeyParameters rsa => (rsa.Modulus.BitLength + 7) / 8,
        ECPublicKeyParameters curve => (curve.Parameters.N.BitLength + 7) / 8 * 2,
        _ => Ed25519PrivateKeyParameters.SignatureSize,
    };

    public bool Fits(SignatureScheme scheme) => this.PublicKey switch
    {
        RsaKeyParameters => scheme is SignatureScheme.RsaPkcs1 or SignatureScheme.RsaPss,
        ECPublicKeyParameters => scheme == SignatureScheme.Ecdsa,
        _ => scheme == SignatureScheme.Ed25519,
    };
}
