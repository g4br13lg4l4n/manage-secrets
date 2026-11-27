using System.Diagnostics;
using System.IO;
using System.Windows.Input;
using ManageSecrets.App.Mvvm;
using ManageSecrets.Core;
using ManageSecrets.Core.Models;
using ManageSecrets.Core.Passwords;
using ManageSecrets.Core.Vault;

namespace ManageSecrets.App.ViewModels;

public sealed class SettingsViewModel : ObservableObject
{
    private readonly VaultSession _session;
    private readonly Action<VaultSettings> _onChanged;
    private readonly Action<string, bool> _showToast;
    private string _currentPassword = "";
    private string _newPassword = "";
    private string _confirmNewPassword = "";
    private string? _changePasswordError;
    private bool _isChangingPassword;
    private StrengthResult _newStrength = StrengthResult.Empty;

    public SettingsViewModel(VaultSession session, Action<VaultSettings> onChanged, Action<string, bool> showToast)
    {
        _session = session;
        _onChanged = onChanged;
        _showToast = showToast;

        ChangePasswordCommand = new AsyncRelayCommand(ChangePasswordAsync, () => !IsChangingPassword);
        OpenVaultFolderCommand = new RelayCommand(OpenVaultFolder);
    }

    private VaultSettings Settings => _session.Data.Settings;

    public IReadOnlyList<Choice<int>> AutoLockOptions { get; } =
    [
        new(1, "1 min"), new(2, "2 min"), new(5, "5 min"), new(15, "15 min"), new(30, "30 min"), new(60, "1 h"), new(0, "Nunca"),
    ];

    public IReadOnlyList<Choice<int>> ClipboardOptions { get; } =
    [
        new(10, "10 s"), new(20, "20 s"), new(30, "30 s"), new(60, "1 min"), new(0, "Nunca"),
    ];

    public ICommand ChangePasswordCommand { get; }
    public ICommand OpenVaultFolderCommand { get; }

    public int AutoLockMinutes
    {
        get => Settings.AutoLockMinutes;
        set => Change(() => Settings.AutoLockMinutes = value);
    }

    public int ClipboardClearSeconds
    {
        get => Settings.ClipboardClearSeconds;
        set => Change(() => Settings.ClipboardClearSeconds = value);
    }

    public bool LockOnSessionLock
    {
        get => Settings.LockOnSessionLock;
        set => Change(() => Settings.LockOnSessionLock = value);
    }

    public bool LockOnMinimize
    {
        get => Settings.LockOnMinimize;
        set => Change(() => Settings.LockOnMinimize = value);
    }

    public bool HideFromScreenCapture
    {
        get => Settings.HideFromScreenCapture;
        set => Change(() => Settings.HideFromScreenCapture = value);
    }

    public string KdfDescription => _session.Kdf.Describe();

    public string EncryptionDescription => "AES-256-GCM · clave de datos aleatoria de 256 bits";

    public string VaultPath => _session.FilePath;

    public string CurrentPassword
    {
        get => _currentPassword;
        set
        {
            if (SetProperty(ref _currentPassword, value)) ChangePasswordError = null;
        }
    }

    public string NewPassword
    {
        get => _newPassword;
        set
        {
            if (!SetProperty(ref _newPassword, value)) return;
            NewStrength = PasswordStrengthEstimator.Evaluate(value);
            ChangePasswordError = null;
        }
    }

    public string ConfirmNewPassword
    {
        get => _confirmNewPassword;
        set
        {
            if (SetProperty(ref _confirmNewPassword, value)) ChangePasswordError = null;
        }
    }

    public StrengthResult NewStrength
    {
        get => _newStrength;
        private set => SetProperty(ref _newStrength, value);
    }

    public string? ChangePasswordError
    {
        get => _changePasswordError;
        private set => SetProperty(ref _changePasswordError, value);
    }

    public bool IsChangingPassword
    {
        get => _isChangingPassword;
        private set
        {
            if (SetProperty(ref _isChangingPassword, value)) CommandManager.InvalidateRequerySuggested();
        }
    }

    private void Change(Action apply)
    {
        apply();
        OnAllPropertiesChanged();
        _onChanged(Settings);
    }

    private async Task ChangePasswordAsync()
    {
        if (CurrentPassword.Length == 0)
        {
            ChangePasswordError = "Escribe tu contraseña maestra actual.";
            return;
        }
        var violations = MasterPasswordPolicy.GetViolations(NewPassword);
        if (violations.Count > 0)
        {
            ChangePasswordError = violations[0];
            return;
        }
        if (NewPassword != ConfirmNewPassword)
        {
            ChangePasswordError = "La confirmación no coincide con la nueva contraseña.";
            return;
        }
        if (NewPassword == CurrentPassword)
        {
            ChangePasswordError = "La nueva contraseña debe ser distinta de la actual.";
            return;
        }

        IsChangingPassword = true;
        try
        {
            var current = CurrentPassword;
            var next = NewPassword;
            await Task.Run(() => _session.ChangeMasterPassword(current, next));

            CurrentPassword = "";
            NewPassword = "";
            ConfirmNewPassword = "";
            OnPropertyChanged(nameof(KdfDescription));
            _showToast("Contraseña maestra actualizada. Úsala la próxima vez que desbloquees.", false);
        }
        catch (VaultException ex)
        {
            ChangePasswordError = ex.Message;
        }
        catch (Exception ex)
        {
            ChangePasswordError = "No se pudo cambiar la contraseña: " + ex.Message;
        }
        finally
        {
            IsChangingPassword = false;
        }
    }

    private void OpenVaultFolder()
    {
        try
        {
            var path = _session.FilePath;
            if (File.Exists(path))
                Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"") { UseShellExecute = true });
            else if (Path.GetDirectoryName(path) is { } dir && Directory.Exists(dir))
                Process.Start(new ProcessStartInfo("explorer.exe", $"\"{dir}\"") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            _showToast("No se pudo abrir la carpeta: " + ex.Message, true);
        }
    }
}
