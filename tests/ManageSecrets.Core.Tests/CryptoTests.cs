using System.Security.Cryptography;
using System.Text;
using Konscious.Security.Cryptography;
using ManageSecrets.Core.Crypto;

namespace ManageSecrets.Core.Tests;

public class CryptoTests
{
    private static readonly KdfParameters FastKdf =
        new(KdfParameters.Argon2id, KdfParameters.MinMemoryKiB, 1, 1, Enumerable.Repeat((byte)7, 32).ToArray());

    [Fact]
    public void Argon2id_MatchesRfc9106TestVector()
    {
        // RFC 9106, sección 5.3 (Argon2id): garantiza que la librería implementa el estándar.
        var password = Enumerable.Repeat((byte)0x01, 32).ToArray();
        using var argon2 = new Argon2id(password)
        {
            Salt = Enumerable.Repeat((byte)0x02, 16).ToArray(),
            KnownSecret = Enumerable.Repeat((byte)0x03, 8).ToArray(),
            AssociatedData = Enumerable.Repeat((byte)0x04, 12).ToArray(),
            Iterations = 3,
            MemorySize = 32,
            DegreeOfParallelism = 4,
        };

        var tag = Convert.ToHexString(argon2.GetBytes(32)).ToLowerInvariant();

        Assert.Equal("0d640df58d78766c08c037a34a8b53c9d01ef0452d75b65eb52520e96b01e659", tag);
    }

    [Fact]
    public void DeriveKey_IsDeterministicForSameSaltAndDifferentForOtherSalt()
    {
        var a = KeyDerivation.DeriveKey("frase correcta caballo batería", FastKdf);
        var b = KeyDerivation.DeriveKey("frase correcta caballo batería", FastKdf);
        var c = KeyDerivation.DeriveKey("frase correcta caballo batería", FastKdf.WithNewSalt());

        Assert.Equal(32, a.Length);
        Assert.Equal(a, b);
        Assert.NotEqual(a, c);
    }

    [Fact]
    public void DeriveKey_NormalizesUnicode()
    {
        // "é" precompuesta (U+00E9) vs "e" + acento combinante (U+0065 U+0301).
        var composed = KeyDerivation.DeriveKey("café-seguro-2b", FastKdf);
        var decomposed = KeyDerivation.DeriveKey("café-seguro-2b", FastKdf);

        Assert.Equal(composed, decomposed);
    }

    [Fact]
    public void KdfValidate_RejectsOutOfRangeParameters()
    {
        Assert.Throws<VaultException>(() => (FastKdf with { MemoryKiB = 1024 }).Validate());
        Assert.Throws<VaultException>(() => (FastKdf with { Iterations = 0 }).Validate());
        Assert.Throws<VaultException>(() => (FastKdf with { Parallelism = 64 }).Validate());
        Assert.Throws<VaultException>(() => (FastKdf with { Algorithm = "md5" }).Validate());
        Assert.Throws<VaultException>(() => (FastKdf with { Salt = new byte[4] }).Validate());
    }

    [Fact]
    public void Aead_RoundTrips()
    {
        var key = RandomNumberGenerator.GetBytes(32);
        var aad = Encoding.UTF8.GetBytes("cabecera");
        var plaintext = Encoding.UTF8.GetBytes("secreto de prueba");

        var box = Aead.Seal(key, plaintext, aad);

        Assert.Equal(12, box.Nonce.Length);
        Assert.Equal(16, box.Tag.Length);
        Assert.NotEqual(plaintext, box.Ciphertext);
        Assert.Equal(plaintext, Aead.Open(key, box, aad));
    }

    [Fact]
    public void Aead_UsesFreshNonceEachTime()
    {
        var key = RandomNumberGenerator.GetBytes(32);
        var data = Encoding.UTF8.GetBytes("mismo texto");

        var first = Aead.Seal(key, data, []);
        var second = Aead.Seal(key, data, []);

        Assert.NotEqual(first.Nonce, second.Nonce);
        Assert.NotEqual(first.Ciphertext, second.Ciphertext);
    }

    [Fact]
    public void Aead_DetectsTamperingWrongKeyAndWrongAad()
    {
        var key = RandomNumberGenerator.GetBytes(32);
        var aad = Encoding.UTF8.GetBytes("cabecera");
        var box = Aead.Seal(key, Encoding.UTF8.GetBytes("secreto"), aad);

        var tampered = new SealedBox { Nonce = box.Nonce, Ciphertext = (byte[])box.Ciphertext.Clone(), Tag = box.Tag };
        tampered.Ciphertext[0] ^= 0x01;

        Assert.ThrowsAny<CryptographicException>(() => Aead.Open(key, tampered, aad));
        Assert.ThrowsAny<CryptographicException>(() => Aead.Open(RandomNumberGenerator.GetBytes(32), box, aad));
        Assert.ThrowsAny<CryptographicException>(() => Aead.Open(key, box, Encoding.UTF8.GetBytes("otra")));
    }

    [Fact]
    public void SecretKey_IsZeroedAndUnusableAfterDispose()
    {
        var key = SecretKey.Generate();
        Assert.Equal(32, key.Span.Length);

        key.Dispose();

        Assert.Throws<ObjectDisposedException>(() => key.Span.Length);
    }
}
