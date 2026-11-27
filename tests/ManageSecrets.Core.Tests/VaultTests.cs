using System.Text;
using System.Text.Json.Nodes;
using ManageSecrets.Core.Crypto;
using ManageSecrets.Core.Models;
using ManageSecrets.Core.Vault;

namespace ManageSecrets.Core.Tests;

public sealed class VaultTests : IDisposable
{
    private const string Master = "Mi-Boveda-Segura-2b!Tq";
    private readonly string _root;
    private readonly VaultService _service;

    public VaultTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "ms-tests-" + Guid.NewGuid().ToString("N"));
        // Parámetros mínimos para que las pruebas sean rápidas; la app usa 64 MiB / t=3 / p=4.
        _service = new VaultService(new VaultStore(_root),
            () => new KdfParameters(KdfParameters.Argon2id, KdfParameters.MinMemoryKiB, 1, 1, System.Security.Cryptography.RandomNumberGenerator.GetBytes(32)));
    }

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void CreateThenUnlock_RoundTripsEntriesAndSettings()
    {
        using (var session = _service.Create("Gabriel", Master))
        {
            session.Data.Entries.Add(new VaultEntry { Title = "Correo", Username = "gabriel@example.com", Password = "S3creto!xyz", Category = EntryCategory.Email });
            session.Data.Settings.AutoLockMinutes = 15;
            session.Save();
        }

        using var reopened = _service.Unlock("gabriel", Master); // usuario sin distinguir mayúsculas
        var entry = Assert.Single(reopened.Data.Entries);
        Assert.Equal("Correo", entry.Title);
        Assert.Equal("S3creto!xyz", entry.Password);
        Assert.Equal(EntryCategory.Email, entry.Category);
        Assert.Equal(15, reopened.Data.Settings.AutoLockMinutes);
        Assert.Equal("Gabriel", reopened.Username);
    }

    [Fact]
    public void Unlock_WithWrongPasswordOrUnknownUser_ThrowsInvalidCredentials()
    {
        _service.Create("gabriel", Master).Dispose();

        var wrongPassword = Assert.Throws<VaultException>(() => _service.Unlock("gabriel", Master + "x"));
        var unknownUser = Assert.Throws<VaultException>(() => _service.Unlock("otro", Master));

        Assert.Equal(VaultError.InvalidCredentials, wrongPassword.Error);
        Assert.Equal(VaultError.InvalidCredentials, unknownUser.Error);
    }

    [Fact]
    public void Create_RejectsDuplicateUserInvalidUsernameAndWeakMasterPassword()
    {
        _service.Create("gabriel", Master).Dispose();

        Assert.Equal(VaultError.UserAlreadyExists, Assert.Throws<VaultException>(() => _service.Create("GABRIEL", Master)).Error);
        Assert.Equal(VaultError.InvalidUsername, Assert.Throws<VaultException>(() => _service.Create("a b", Master)).Error);
        Assert.Equal(VaultError.WeakMasterPassword, Assert.Throws<VaultException>(() => _service.Create("nuevo", "password123")).Error);
    }

    [Fact]
    public void VaultFile_NeverContainsSecretsInPlainText()
    {
        using (var session = _service.Create("gabriel", Master))
        {
            session.Data.Entries.Add(new VaultEntry { Title = "BancoSecreto", Username = "usuario-unico-42", Password = "Pw-Ultra-Unica-987" });
            session.Save();
        }

        var path = _service.Store.GetVaultPath("gabriel");
        var raw = File.ReadAllText(path, Encoding.UTF8);

        Assert.DoesNotContain("BancoSecreto", raw);
        Assert.DoesNotContain("usuario-unico-42", raw);
        Assert.DoesNotContain("Pw-Ultra-Unica-987", raw);
        Assert.DoesNotContain("gabriel", raw);
        Assert.DoesNotContain(Master, raw);
        Assert.Contains("MSVAULT", raw);
    }

    [Fact]
    public void Unlock_DetectsTamperedPayload()
    {
        _service.Create("gabriel", Master).Dispose();
        var path = _service.Store.GetVaultPath("gabriel");

        var json = JsonNode.Parse(File.ReadAllText(path))!;
        var ciphertext = Convert.FromBase64String(json["payload"]!["ciphertext"]!.GetValue<string>());
        ciphertext[^1] ^= 0xFF;
        json["payload"]!["ciphertext"] = Convert.ToBase64String(ciphertext);
        File.WriteAllText(path, json.ToJsonString());

        var ex = Assert.Throws<VaultException>(() => _service.Unlock("gabriel", Master));
        Assert.Equal(VaultError.Corrupted, ex.Error);
    }

    [Fact]
    public void Unlock_FailsIfVaultFileIsMovedToAnotherUser()
    {
        _service.Create("gabriel", Master).Dispose();
        var source = _service.Store.GetVaultPath("gabriel");
        var target = _service.Store.GetVaultPath("intruso");
        File.Copy(source, target);

        // Misma contraseña, pero el usuario forma parte del AAD: el archivo no se puede reutilizar.
        var ex = Assert.Throws<VaultException>(() => _service.Unlock("intruso", Master));
        Assert.Equal(VaultError.InvalidCredentials, ex.Error);
    }

    [Fact]
    public void Unlock_RejectsGarbageFile()
    {
        var path = _service.Store.GetVaultPath("gabriel");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "esto no es json");

        Assert.Equal(VaultError.Corrupted, Assert.Throws<VaultException>(() => _service.Unlock("gabriel", Master)).Error);
    }

    [Fact]
    public void Save_UsesNewNonceAndKeepsEncryptedBackup()
    {
        using var session = _service.Create("gabriel", Master);
        var path = session.FilePath;
        var firstNonce = JsonNode.Parse(File.ReadAllText(path))!["payload"]!["nonce"]!.GetValue<string>();

        session.Save();

        var secondNonce = JsonNode.Parse(File.ReadAllText(path))!["payload"]!["nonce"]!.GetValue<string>();
        Assert.NotEqual(firstNonce, secondNonce);
        Assert.True(File.Exists(VaultStore.BackupPathFor(path)));
        Assert.False(File.Exists(path + ".tmp"));
    }

    [Fact]
    public void ChangeMasterPassword_OnlyNewPasswordWorksAndBackupIsRemoved()
    {
        const string newMaster = "Otra-Frase-Larga-y-Fuerte-77#";
        using (var session = _service.Create("gabriel", Master))
        {
            session.Data.Entries.Add(new VaultEntry { Title = "Wifi", Password = "clave-wifi" });
            session.Save();

            Assert.Throws<VaultException>(() => session.ChangeMasterPassword("incorrecta", newMaster));
            session.ChangeMasterPassword(Master, newMaster);

            Assert.False(File.Exists(VaultStore.BackupPathFor(session.FilePath)));
            Assert.True(session.VerifyMasterPassword(newMaster));
            Assert.False(session.VerifyMasterPassword(Master));

            // La sesión sigue funcionando con la nueva clave de datos.
            session.Save();
        }

        Assert.Throws<VaultException>(() => _service.Unlock("gabriel", Master));
        using var reopened = _service.Unlock("gabriel", newMaster);
        Assert.Equal("Wifi", Assert.Single(reopened.Data.Entries).Title);
    }

    [Fact]
    public void DisposedSession_CannotSave()
    {
        var session = _service.Create("gabriel", Master);
        session.Dispose();

        Assert.True(session.IsDisposed);
        Assert.Throws<ObjectDisposedException>(() => session.Save());
    }

    [Fact]
    public void Entry_SetPassword_KeepsBoundedHistory()
    {
        var entry = new VaultEntry { Password = "inicial" };
        for (var i = 0; i < 15; i++) entry.SetPassword($"clave-{i}", DateTimeOffset.Now);

        Assert.Equal("clave-14", entry.Password);
        Assert.Equal(VaultEntry.MaxPasswordHistory, entry.PasswordHistory.Count);
        Assert.Equal("clave-13", entry.PasswordHistory[0].Password);

        entry.SetPassword("clave-14", DateTimeOffset.Now); // sin cambio, no duplica
        Assert.Equal("clave-13", entry.PasswordHistory[0].Password);
    }

    [Theory]
    [InlineData("ab", false)]
    [InlineData("gabriel", true)]
    [InlineData("gabo.dev_01@mx", true)]
    [InlineData("con espacio", false)]
    [InlineData("ñandú", true)]
    public void ValidateUsername(string username, bool valid)
    {
        Assert.Equal(valid, VaultStore.ValidateUsername(username) is null);
    }
}
