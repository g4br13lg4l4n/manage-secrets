using System.Text;
using ManageSecrets.Core.Crypto;

namespace ManageSecrets.Core.Vault;

/// <summary>
/// Formato del archivo .msvault (JSON). Solo la cabecera (formato, versión, parámetros KDF) está en claro;
/// la clave de datos y el contenido van cifrados con AES-256-GCM.
/// </summary>
internal sealed class VaultEnvelope
{
    public const string FormatId = "MSVAULT";
    public const int CurrentVersion = 1;

    public string Format { get; set; } = FormatId;
    public int Version { get; set; } = CurrentVersion;
    public KdfDto Kdf { get; set; } = new();
    public SealedBoxDto WrappedKey { get; set; } = new();
    public SealedBoxDto Payload { get; set; } = new();

    /// <summary>
    /// Cabecera canónica que se autentica como AAD. Incluye el usuario normalizado: si alguien renombra
    /// o intercambia archivos de bóveda entre usuarios, el descifrado falla.
    /// </summary>
    public static byte[] BuildAssociatedData(string normalizedUsername, int version, KdfParameters kdf, string purpose)
    {
        var header = string.Join('|',
            FormatId,
            $"v{version}",
            normalizedUsername,
            kdf.Algorithm,
            $"m={kdf.MemoryKiB}",
            $"t={kdf.Iterations}",
            $"p={kdf.Parallelism}",
            Convert.ToBase64String(kdf.Salt),
            purpose);
        return Encoding.UTF8.GetBytes(header);
    }
}

internal sealed class KdfDto
{
    public string Algorithm { get; set; } = KdfParameters.Argon2id;
    public int MemoryKiB { get; set; }
    public int Iterations { get; set; }
    public int Parallelism { get; set; }
    public byte[] Salt { get; set; } = [];

    public static KdfDto From(KdfParameters p) => new()
    {
        Algorithm = p.Algorithm,
        MemoryKiB = p.MemoryKiB,
        Iterations = p.Iterations,
        Parallelism = p.Parallelism,
        Salt = p.Salt,
    };

    public KdfParameters ToParameters() => new(Algorithm, MemoryKiB, Iterations, Parallelism, Salt ?? []);
}

internal sealed class SealedBoxDto
{
    public byte[] Nonce { get; set; } = [];
    public byte[] Ciphertext { get; set; } = [];
    public byte[] Tag { get; set; } = [];

    public static SealedBoxDto From(SealedBox box) => new() { Nonce = box.Nonce, Ciphertext = box.Ciphertext, Tag = box.Tag };

    public SealedBox ToBox() => new() { Nonce = Nonce ?? [], Ciphertext = Ciphertext ?? [], Tag = Tag ?? [] };
}
