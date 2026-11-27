using ManageSecrets.Core.Passwords;

namespace ManageSecrets.Core.Models;

public enum EntryCategory
{
    Web,
    App,
    Email,
    Finance,
    Network,
    Development,
    Other,
}

/// <summary>Contenido de la bóveda. Se serializa a JSON y se cifra completo (nada de esto queda en claro en disco).</summary>
public sealed class VaultData
{
    public int SchemaVersion { get; set; } = 1;
    public string Username { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.Now;
    public List<VaultEntry> Entries { get; set; } = [];
    public VaultSettings Settings { get; set; } = new();
}

public sealed class VaultEntry
{
    public const int MaxPasswordHistory = 10;

    public Guid Id { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = "";
    public string Username { get; set; } = "";
    public string Password { get; set; } = "";
    public string Url { get; set; } = "";
    public string Notes { get; set; } = "";
    public EntryCategory Category { get; set; } = EntryCategory.Web;
    public bool IsFavorite { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.Now;
    public DateTimeOffset ModifiedAt { get; set; } = DateTimeOffset.Now;
    public DateTimeOffset PasswordChangedAt { get; set; } = DateTimeOffset.Now;
    public List<PasswordHistoryItem> PasswordHistory { get; set; } = [];

    /// <summary>Cambia la contraseña guardando la anterior en el historial (máx. 10).</summary>
    public void SetPassword(string newPassword, DateTimeOffset now)
    {
        if (string.Equals(Password, newPassword, StringComparison.Ordinal)) return;

        if (!string.IsNullOrEmpty(Password))
        {
            PasswordHistory.Insert(0, new PasswordHistoryItem { Password = Password, ChangedAt = now });
            if (PasswordHistory.Count > MaxPasswordHistory)
                PasswordHistory.RemoveRange(MaxPasswordHistory, PasswordHistory.Count - MaxPasswordHistory);
        }

        Password = newPassword;
        PasswordChangedAt = now;
    }
}

public sealed class PasswordHistoryItem
{
    public string Password { get; set; } = "";
    public DateTimeOffset ChangedAt { get; set; }
}

/// <summary>Preferencias por usuario. Viven dentro de la bóveda cifrada para que no puedan alterarse desde fuera.</summary>
public sealed class VaultSettings
{
    /// <summary>Minutos de inactividad del sistema antes de bloquear. 0 = nunca.</summary>
    public int AutoLockMinutes { get; set; } = 5;
    public bool LockOnSessionLock { get; set; } = true;
    public bool LockOnMinimize { get; set; }
    /// <summary>Segundos antes de limpiar el portapapeles. 0 = nunca.</summary>
    public int ClipboardClearSeconds { get; set; } = 20;
    public bool HideFromScreenCapture { get; set; }
    public PasswordGeneratorOptions Generator { get; set; } = new();
}
