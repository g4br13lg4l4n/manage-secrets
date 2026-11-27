using System.Security.Cryptography;

namespace ManageSecrets.Core.Crypto;

/// <summary>Resultado de un cifrado autenticado: nonce + texto cifrado + etiqueta de autenticación.</summary>
public sealed class SealedBox
{
    public required byte[] Nonce { get; init; }
    public required byte[] Ciphertext { get; init; }
    public required byte[] Tag { get; init; }
}

/// <summary>
/// Cifrado autenticado AES-256-GCM (System.Security.Cryptography.AesGcm, implementado por CNG en Windows).
/// Nonce aleatorio de 96 bits por cada operación; etiqueta de 128 bits.
/// </summary>
public static class Aead
{
    public const int NonceSize = 12;
    public const int TagSize = 16;

    public static SealedBox Seal(ReadOnlySpan<byte> key, ReadOnlySpan<byte> plaintext, ReadOnlySpan<byte> associatedData)
    {
        var nonce = RandomNumberGenerator.GetBytes(NonceSize);
        var ciphertext = new byte[plaintext.Length];
        var tag = new byte[TagSize];

        using var aes = new AesGcm(key, TagSize);
        aes.Encrypt(nonce, plaintext, ciphertext, tag, associatedData);

        return new SealedBox { Nonce = nonce, Ciphertext = ciphertext, Tag = tag };
    }

    /// <summary>Descifra y verifica. Lanza <see cref="AuthenticationTagMismatchException"/> si la clave es incorrecta o hubo manipulación.</summary>
    public static byte[] Open(ReadOnlySpan<byte> key, SealedBox box, ReadOnlySpan<byte> associatedData)
    {
        if (box.Nonce.Length != NonceSize || box.Tag.Length != TagSize)
            throw new CryptographicException("Formato de bloque cifrado inválido.");

        var plaintext = new byte[box.Ciphertext.Length];
        using var aes = new AesGcm(key, TagSize);
        try
        {
            aes.Decrypt(box.Nonce, box.Ciphertext, box.Tag, plaintext, associatedData);
            return plaintext;
        }
        catch
        {
            CryptographicOperations.ZeroMemory(plaintext);
            throw;
        }
    }
}
