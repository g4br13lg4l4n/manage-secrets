using System.Security.Cryptography;
using System.Text;
using Konscious.Security.Cryptography;

namespace ManageSecrets.Core.Crypto;

/// <summary>Deriva la clave de cifrado de claves (KEK) a partir de la contraseña maestra con Argon2id.</summary>
public static class KeyDerivation
{
    public const int KeySize = 32; // 256 bits

    public static byte[] DeriveKey(string password, KdfParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(password);
        parameters.Validate();

        byte[] passwordBytes = EncodePassword(password);
        try
        {
            using var argon2 = new Argon2id(passwordBytes)
            {
                Salt = parameters.Salt,
                MemorySize = parameters.MemoryKiB,
                Iterations = parameters.Iterations,
                DegreeOfParallelism = parameters.Parallelism,
            };
            return argon2.GetBytes(KeySize);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(passwordBytes);
        }
    }

    /// <summary>
    /// Normaliza a Unicode NFKC antes de codificar en UTF-8 (recomendación NIST SP 800-63B),
    /// para que "é" escrita con teclados distintos produzca la misma clave.
    /// </summary>
    internal static byte[] EncodePassword(string password) =>
        Encoding.UTF8.GetBytes(password.Normalize(NormalizationForm.FormKC));
}
