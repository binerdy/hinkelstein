using System.Security.Cryptography;
using Hinkelstein.Core.Foundation.Cryptography;
using Hinkelstein.Core.Passwords;

namespace Hinkelstein.Tests;

public sealed class CryptographyTests
{
    private static readonly byte[] Message = "the menhir stands"u8.ToArray();

    [Fact]
    public void A_sealed_box_opens_only_with_its_key_and_context()
    {
        using var key = SecretBytes.Random(32);
        using var otherKey = SecretBytes.Random(32);
        var box = SealedBox.Seal(key.Span, Message, "here");

        using var opened = SealedBox.Open(key.Span, box, "here");

        Assert.Equal(Message, opened.Span.ToArray());
        Assert.ThrowsAny<CryptographicException>(() => SealedBox.Open(otherKey.Span, box, "here"));
        Assert.ThrowsAny<CryptographicException>(() => SealedBox.Open(key.Span, box, "there"));
    }

    [Fact]
    public void Every_changed_byte_of_a_sealed_box_is_noticed()
    {
        using var key = SecretBytes.Random(32);
        var box = SealedBox.Seal(key.Span, Message, "here");

        for (var index = 0; index < box.Length; index++)
        {
            var tampered = (byte[])box.Clone();
            tampered[index] ^= 1;
            Assert.ThrowsAny<CryptographicException>(() => SealedBox.Open(key.Span, tampered, "here"));
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(HybridEncryptionKey.CiphertextSize - 1)]
    [InlineData(HybridEncryptionKey.CiphertextSize + 40)]
    public void Hybrid_encryption_needs_both_halves(int tamperedByte)
    {
        using var key = HybridEncryptionKey.Random();
        var box = HybridEncryptionKey.Seal(key.PublicKey.Span, Message, "here");
        using var opened = key.Open(box, "here");
        Assert.Equal(Message, opened.Span.ToArray());

        box[tamperedByte] ^= 1;

        Assert.ThrowsAny<CryptographicException>(() => key.Open(box, "here"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(HybridSigningKey.SignatureSize - 100)]
    public void Hybrid_signatures_need_both_halves(int tamperedByte)
    {
        using var seed = SecretBytes.Random(32);
        using var key = HybridSigningKey.FromSeed(seed.Span);
        var signature = key.Sign(Message, "here");
        Assert.True(HybridSigningKey.Verify(key.PublicKey.Span, Message, signature, "here"));
        Assert.False(HybridSigningKey.Verify(key.PublicKey.Span, Message, signature, "there"));

        signature[tamperedByte] ^= 1;

        Assert.False(HybridSigningKey.Verify(key.PublicKey.Span, Message, signature, "here"));
    }

    [Fact]
    public void The_same_seed_gives_the_same_keys()
    {
        using var seed = SecretBytes.Random(32);
        using var first = HybridEncryptionKey.FromSeed(seed.Span);
        using var second = HybridEncryptionKey.FromSeed(seed.Span);
        Assert.Equal(first.PublicKey.ToArray(), second.PublicKey.ToArray());
    }

    [Fact]
    public void Codes_survive_being_read_aloud()
    {
        var bytes = RandomNumberGenerator.GetBytes(33);
        var text = Fingerprint.Group(Fingerprint.Encode(bytes));
        Assert.Equal(bytes, Fingerprint.Decode(text.Replace('0', 'o').Replace('1', 'l'), bytes.Length));
    }

    [Fact]
    public void The_end_of_a_certificate_is_found_and_anything_else_is_left_alone()
    {
        var now = new DateTimeOffset(2026, 12, 29, 0, 0, 0, TimeSpan.Zero);
        var certificate = KeyPair.CreateCertificate(KeyPair.Create(KeyPairKind.P256).PrivateKey, "web", now);
        var bare = string.Concat(certificate.Split('\n').Where(line => !line.StartsWith("-----", StringComparison.Ordinal)));

        Assert.Equal(now.AddYears(50), KeyPair.ExpiryOf(certificate));
        Assert.Equal(now.AddYears(50), KeyPair.ExpiryOf(bare));
        Assert.Equal(KeyPair.ThumbprintOf(certificate), KeyPair.ThumbprintOf(bare));
        Assert.All(
            [string.Empty, "granite", "MIIB", "MAA=", "MAMCAQE=", "-----BEGIN CERTIFICATE-----", "-----BEGIN CERTIFICATE-----\nMAMCAQE=\n-----END CERTIFICATE-----", "-----BEGIN CERTIFICATE-----\n!!!\n-----END CERTIFICATE-----", bare[..200], bare[4..]],
            text =>
            {
                Assert.Null(KeyPair.ExpiryOf(text));
                Assert.Empty(KeyPair.ThumbprintOf(text));
                Assert.Empty(KeyPair.Sha1ThumbprintOf(text));
                Assert.Empty(KeyPair.PublicKeyOf(text));
            });
        for (var length = 0; length < bare.Length; length += 4)
        {
            Assert.Null(KeyPair.ExpiryOf(bare[..length]));
        }
    }
}
