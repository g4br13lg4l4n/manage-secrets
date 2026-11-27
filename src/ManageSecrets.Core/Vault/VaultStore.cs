using System.Security.Cryptography;
using System.Text;

namespace ManageSecrets.Core.Vault;

/// <summary>
/// Ubicación y escritura de los archivos de bóveda. Por defecto en %LOCALAPPDATA%\ManageSecrets\vaults,
/// carpeta que Windows ya restringe al usuario actual. Nada se envía a la red.
/// </summary>
public sealed class VaultStore
{
    public const string VaultExtension = ".msvault";
    public const int MinUsernameLength = 3;
    public const int MaxUsernameLength = 64;

    public VaultStore(string rootDirectory)
    {
        RootDirectory = rootDirectory;
    }

    public static string DefaultRootDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ManageSecrets");

    public string RootDirectory { get; }

    public string VaultsDirectory => Path.Combine(RootDirectory, "vaults");

    public static string NormalizeUsername(string username) =>
        username.Trim().Normalize(NormalizationForm.FormKC).ToLowerInvariant();

    /// <summary>Devuelve un mensaje de error en español o null si el nombre de usuario es válido.</summary>
    public static string? ValidateUsername(string? username)
    {
        var value = username?.Trim() ?? "";
        if (value.Length < MinUsernameLength)
            return $"El usuario debe tener al menos {MinUsernameLength} caracteres.";
        if (value.Length > MaxUsernameLength)
            return $"El usuario no puede tener más de {MaxUsernameLength} caracteres.";
        foreach (var c in value)
        {
            if (!(char.IsLetterOrDigit(c) || c is '.' or '_' or '-' or '@'))
                return "Usa solo letras, números y los símbolos . _ - @ (sin espacios).";
        }
        return null;
    }

    /// <summary>
    /// El nombre del archivo es un hash del usuario normalizado: evita caracteres inválidos en el sistema
    /// de archivos y no expone el nombre de usuario en el nombre del archivo.
    /// </summary>
    public string GetVaultPath(string username)
    {
        var normalized = NormalizeUsername(username);
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes("ManageSecrets.vault-id|" + normalized));
        var id = Convert.ToHexString(hash, 0, 16).ToLowerInvariant();
        return Path.Combine(VaultsDirectory, id + VaultExtension);
    }

    public bool Exists(string username) => File.Exists(GetVaultPath(username));

    public bool AnyVaultExists() =>
        Directory.Exists(VaultsDirectory) && Directory.EnumerateFiles(VaultsDirectory, "*" + VaultExtension).Any();

    internal static byte[] Read(string path) => File.ReadAllBytes(path);

    /// <summary>
    /// Escritura atómica: se escribe un temporal con write-through y luego se reemplaza el archivo,
    /// conservando la versión anterior como .bak (también cifrada). Un corte de luz no deja la bóveda a medias.
    /// </summary>
    internal static void WriteAtomic(string path, byte[] content)
    {
        var directory = Path.GetDirectoryName(path)!;
        Directory.CreateDirectory(directory);

        var tempPath = path + ".tmp";
        using (var stream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
        {
            stream.Write(content);
            stream.Flush(flushToDisk: true);
        }

        if (File.Exists(path))
            File.Replace(tempPath, path, BackupPathFor(path), ignoreMetadataErrors: true);
        else
            File.Move(tempPath, path);
    }

    internal static string BackupPathFor(string path) => path + ".bak";

    internal static void DeleteBackup(string path)
    {
        var backup = BackupPathFor(path);
        if (!File.Exists(backup)) return;

        // Sobrescribe antes de borrar (best effort; en SSD el sistema puede conservar bloques antiguos).
        try
        {
            var length = new FileInfo(backup).Length;
            using (var stream = new FileStream(backup, FileMode.Open, FileAccess.Write, FileShare.None))
            {
                var zeros = new byte[Math.Min(length, 64 * 1024)];
                long written = 0;
                while (written < length)
                {
                    var chunk = (int)Math.Min(zeros.Length, length - written);
                    stream.Write(zeros, 0, chunk);
                    written += chunk;
                }
                stream.Flush(flushToDisk: true);
            }
        }
        catch (IOException)
        {
            // Si no se puede sobrescribir, al menos se intenta borrar.
        }

        File.Delete(backup);
    }
}
