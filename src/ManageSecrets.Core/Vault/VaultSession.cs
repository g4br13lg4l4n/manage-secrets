using System.Security.Cryptography;
using System.Text.Json;
using ManageSecrets.Core.Crypto;
using ManageSecrets.Core.Models;
using ManageSecrets.Core.Passwords;

namespace ManageSecrets.Core.Vault;

/// <summary>
/// Bóveda desbloqueada en memoria. Mantiene solo la clave de datos (DEK) en un búfer fijo que se borra al
/// bloquear; la contraseña maestra y la KEK nunca se conservan.
/// </summary>
public sealed class VaultSession : IDisposable
{
    private readonly string _normalizedUsername;
    private readonly Func<KdfParameters> _kdfFactory;
    private KdfParameters _kdf;
    private SealedBox _wrappedKey;
    private SecretKey _dataKey;
    private bool _disposed;

    internal VaultSession(
        string filePath,
        string normalizedUsername,
        KdfParameters kdf,
        SealedBox wrappedKey,
        SecretKey dataKey,
        VaultData data,
        Func<KdfParameters> kdfFactory)
    {
        FilePath = filePath;
        _normalizedUsername = normalizedUsername;
        _kdf = kdf;
        _wrappedKey = wrappedKey;
        _dataKey = dataKey;
        _kdfFactory = kdfFactory;
        Data = data;
    }

    public VaultData Data { get; }

    public string Username => Data.Username;

    public string FilePath { get; }

    public KdfParameters Kdf => _kdf;

    public bool IsDisposed => _disposed;

    /// <summary>Cifra y guarda la bóveda. Cada guardado usa un nonce nuevo.</summary>
    public void Save()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        Write(_kdf, _wrappedKey, _dataKey);
    }

    public bool VerifyMasterPassword(string password)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var kek = KeyDerivation.DeriveKey(password, _kdf);
        try
        {
            var aad = VaultEnvelope.BuildAssociatedData(_normalizedUsername, VaultEnvelope.CurrentVersion, _kdf, "key");
            var raw = Aead.Open(kek, _wrappedKey, aad);
            CryptographicOperations.ZeroMemory(raw);
            return true;
        }
        catch (CryptographicException)
        {
            return false;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(kek);
        }
    }

    /// <summary>
    /// Cambia la contraseña maestra: nueva sal, parámetros KDF vigentes y nueva clave de datos.
    /// El estado en memoria solo se actualiza si el archivo se escribió correctamente.
    /// Después elimina el respaldo .bak, que seguiría abriéndose con la contraseña anterior.
    /// </summary>
    public void ChangeMasterPassword(string currentPassword, string newPassword)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (!VerifyMasterPassword(currentPassword))
            throw new VaultException(VaultError.InvalidCredentials, "La contraseña maestra actual no es correcta.");

        var violations = MasterPasswordPolicy.GetViolations(newPassword);
        if (violations.Count > 0)
            throw new VaultException(VaultError.WeakMasterPassword, string.Join(Environment.NewLine, violations));

        var newKdf = _kdfFactory();
        var newDataKey = SecretKey.Generate();
        try
        {
            var newWrappedKey = VaultService.WrapDataKey(newPassword, _normalizedUsername, newKdf, newDataKey);
            Write(newKdf, newWrappedKey, newDataKey);

            var oldKey = _dataKey;
            _kdf = newKdf;
            _wrappedKey = newWrappedKey;
            _dataKey = newDataKey;
            oldKey.Dispose();
        }
        catch
        {
            newDataKey.Dispose();
            throw;
        }

        try
        {
            VaultStore.DeleteBackup(FilePath);
        }
        catch (IOException)
        {
            // No es crítico: la bóveda nueva ya está guardada.
        }
    }

    private void Write(KdfParameters kdf, SealedBox wrappedKey, SecretKey dataKey)
    {
        byte[] json = JsonSerializer.SerializeToUtf8Bytes(Data, VaultJson.Payload);
        try
        {
            var aad = VaultEnvelope.BuildAssociatedData(_normalizedUsername, VaultEnvelope.CurrentVersion, kdf, "payload");
            var payload = Aead.Seal(dataKey.Span, json, aad);

            var envelope = new VaultEnvelope
            {
                Kdf = KdfDto.From(kdf),
                WrappedKey = SealedBoxDto.From(wrappedKey),
                Payload = SealedBoxDto.From(payload),
            };

            var bytes = JsonSerializer.SerializeToUtf8Bytes(envelope, VaultJson.Envelope);
            VaultStore.WriteAtomic(FilePath, bytes);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new VaultException(VaultError.IoFailure, "No se pudo guardar la bóveda: " + ex.Message, ex);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(json);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _dataKey.Dispose();
        Data.Entries.Clear();
        _disposed = true;
    }
}
