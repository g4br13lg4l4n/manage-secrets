using System.Security.Cryptography;
using System.Text.Json;
using ManageSecrets.Core.Crypto;
using ManageSecrets.Core.Models;
using ManageSecrets.Core.Passwords;

namespace ManageSecrets.Core.Vault;

/// <summary>
/// Crea y abre bóvedas. Jerarquía de claves:
/// contraseña maestra → Argon2id → KEK (no se guarda) → descifra la clave de datos (DEK, aleatoria de 256 bits)
/// → la DEK descifra el contenido. Ambos cifrados son AES-256-GCM.
/// </summary>
public sealed class VaultService
{
    private readonly Func<KdfParameters> _kdfFactory;

    public VaultService(VaultStore store, Func<KdfParameters>? kdfFactory = null)
    {
        Store = store;
        _kdfFactory = kdfFactory ?? KdfParameters.CreateDefault;
    }

    public VaultStore Store { get; }

    public VaultSession Create(string username, string masterPassword)
    {
        var usernameError = VaultStore.ValidateUsername(username);
        if (usernameError is not null)
            throw new VaultException(VaultError.InvalidUsername, usernameError);

        if (Store.Exists(username))
            throw new VaultException(VaultError.UserAlreadyExists, "Ya existe una bóveda con ese usuario en este equipo.");

        var violations = MasterPasswordPolicy.GetViolations(masterPassword);
        if (violations.Count > 0)
            throw new VaultException(VaultError.WeakMasterPassword, string.Join(Environment.NewLine, violations));

        var normalized = VaultStore.NormalizeUsername(username);
        var kdf = _kdfFactory();
        var dataKey = SecretKey.Generate();
        try
        {
            var wrappedKey = WrapDataKey(masterPassword, normalized, kdf, dataKey);
            var data = new VaultData { Username = username.Trim(), CreatedAt = DateTimeOffset.Now };
            var session = new VaultSession(Store.GetVaultPath(username), normalized, kdf, wrappedKey, dataKey, data, _kdfFactory);
            session.Save();
            return session;
        }
        catch
        {
            dataKey.Dispose();
            throw;
        }
    }

    public VaultSession Unlock(string username, string masterPassword)
    {
        var path = Store.GetVaultPath(username);
        if (VaultStore.ValidateUsername(username) is not null || !File.Exists(path))
            throw InvalidCredentials();

        var normalized = VaultStore.NormalizeUsername(username);
        var envelope = ReadEnvelope(path);
        var kdf = envelope.Kdf.ToParameters();
        kdf.Validate();

        SecretKey dataKey;
        var kek = KeyDerivation.DeriveKey(masterPassword, kdf);
        try
        {
            var aad = VaultEnvelope.BuildAssociatedData(normalized, envelope.Version, kdf, "key");
            var rawKey = Aead.Open(kek, envelope.WrappedKey.ToBox(), aad);
            dataKey = SecretKey.TakeOwnership(rawKey);
        }
        catch (CryptographicException)
        {
            // Contraseña incorrecta (la etiqueta GCM no coincide). No distinguimos más para no dar pistas.
            throw InvalidCredentials();
        }
        finally
        {
            CryptographicOperations.ZeroMemory(kek);
        }

        try
        {
            var data = DecryptPayload(envelope, normalized, kdf, dataKey);
            return new VaultSession(path, normalized, kdf, envelope.WrappedKey.ToBox(), dataKey, data, _kdfFactory);
        }
        catch
        {
            dataKey.Dispose();
            throw;
        }
    }

    internal static SealedBox WrapDataKey(string masterPassword, string normalizedUsername, KdfParameters kdf, SecretKey dataKey)
    {
        var kek = KeyDerivation.DeriveKey(masterPassword, kdf);
        try
        {
            var aad = VaultEnvelope.BuildAssociatedData(normalizedUsername, VaultEnvelope.CurrentVersion, kdf, "key");
            return Aead.Seal(kek, dataKey.Span, aad);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(kek);
        }
    }

    private static VaultEnvelope ReadEnvelope(string path)
    {
        try
        {
            var bytes = VaultStore.Read(path);
            var envelope = JsonSerializer.Deserialize<VaultEnvelope>(bytes, VaultJson.Envelope)
                ?? throw new VaultException(VaultError.Corrupted, "El archivo de la bóveda está vacío.");

            if (envelope.Format != VaultEnvelope.FormatId)
                throw new VaultException(VaultError.UnsupportedFormat, "El archivo no es una bóveda de ManageSecrets.");
            if (envelope.Version != VaultEnvelope.CurrentVersion)
                throw new VaultException(VaultError.UnsupportedFormat, $"Versión de bóveda no soportada: {envelope.Version}.");
            if (envelope.Kdf is null || envelope.WrappedKey is null || envelope.Payload is null)
                throw new VaultException(VaultError.Corrupted, "El archivo de la bóveda está incompleto.");

            return envelope;
        }
        catch (JsonException ex)
        {
            throw new VaultException(VaultError.Corrupted, "El archivo de la bóveda está dañado.", ex);
        }
        catch (IOException ex)
        {
            throw new VaultException(VaultError.IoFailure, "No se pudo leer el archivo de la bóveda.", ex);
        }
    }

    private static VaultData DecryptPayload(VaultEnvelope envelope, string normalized, KdfParameters kdf, SecretKey dataKey)
    {
        byte[] plaintext;
        try
        {
            var aad = VaultEnvelope.BuildAssociatedData(normalized, envelope.Version, kdf, "payload");
            plaintext = Aead.Open(dataKey.Span, envelope.Payload.ToBox(), aad);
        }
        catch (CryptographicException ex)
        {
            throw new VaultException(VaultError.Corrupted, "El contenido de la bóveda fue modificado o está dañado.", ex);
        }

        try
        {
            var data = JsonSerializer.Deserialize<VaultData>(plaintext, VaultJson.Payload)
                ?? throw new VaultException(VaultError.Corrupted, "El contenido de la bóveda está vacío.");
            data.Entries ??= [];
            data.Settings ??= new VaultSettings();
            data.Settings.Generator ??= new PasswordGeneratorOptions();
            return data;
        }
        catch (JsonException ex)
        {
            throw new VaultException(VaultError.Corrupted, "El contenido de la bóveda no tiene un formato válido.", ex);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintext);
        }
    }

    private static VaultException InvalidCredentials() =>
        new(VaultError.InvalidCredentials, "Usuario o contraseña maestra incorrectos.");
}
