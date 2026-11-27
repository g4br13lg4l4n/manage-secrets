using System.Security.Cryptography;

namespace ManageSecrets.Core.Crypto;

/// <summary>
/// Parámetros de derivación de clave (KDF). Se guardan en claro en la cabecera de la bóveda
/// para poder subirlos en el futuro sin romper bóvedas existentes, y se autentican como AAD.
/// </summary>
public sealed record KdfParameters(string Algorithm, int MemoryKiB, int Iterations, int Parallelism, byte[] Salt)
{
    public const string Argon2id = "argon2id";
    public const int SaltSize = 32;

    // Límites defensivos: evitan que un archivo manipulado provoque un consumo absurdo de memoria/CPU.
    public const int MinMemoryKiB = 8 * 1024;          // 8 MiB
    public const int MaxMemoryKiB = 4 * 1024 * 1024;   // 4 GiB
    public const int MaxIterations = 100;
    public const int MaxParallelism = 16;

    /// <summary>
    /// Valores por defecto: segunda opción recomendada de RFC 9106 (t=3, m=64 MiB, p=4),
    /// por encima del mínimo de OWASP (m=19 MiB, t=2, p=1).
    /// </summary>
    public static KdfParameters CreateDefault() =>
        new(Argon2id, MemoryKiB: 64 * 1024, Iterations: 3, Parallelism: 4, Salt: RandomNumberGenerator.GetBytes(SaltSize));

    public KdfParameters WithNewSalt() => this with { Salt = RandomNumberGenerator.GetBytes(SaltSize) };

    public void Validate()
    {
        if (!string.Equals(Algorithm, Argon2id, StringComparison.Ordinal))
            throw new VaultException(VaultError.UnsupportedFormat, $"Algoritmo KDF no soportado: {Algorithm}");
        if (MemoryKiB < MinMemoryKiB || MemoryKiB > MaxMemoryKiB)
            throw new VaultException(VaultError.Corrupted, "Parámetro de memoria KDF fuera de rango.");
        if (Iterations < 1 || Iterations > MaxIterations)
            throw new VaultException(VaultError.Corrupted, "Parámetro de iteraciones KDF fuera de rango.");
        if (Parallelism < 1 || Parallelism > MaxParallelism)
            throw new VaultException(VaultError.Corrupted, "Parámetro de paralelismo KDF fuera de rango.");
        if (Salt is null || Salt.Length < 16)
            throw new VaultException(VaultError.Corrupted, "Sal KDF inválida.");
    }

    public string Describe() => $"Argon2id · {MemoryKiB / 1024} MiB · {Iterations} iteraciones · {Parallelism} hilos";
}
