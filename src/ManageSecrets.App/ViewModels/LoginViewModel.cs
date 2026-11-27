using System.Windows.Input;
using System.Windows.Threading;
using ManageSecrets.App.Mvvm;
using ManageSecrets.App.Services;
using ManageSecrets.Core;
using ManageSecrets.Core.Passwords;
using ManageSecrets.Core.Vault;

namespace ManageSecrets.App.ViewModels;

/// <summary>Inicio de sesión, creación de bóveda y pantalla de desbloqueo.</summary>
public sealed class LoginViewModel : ObservableObject
{
    private readonly VaultService _vaultService;
    private readonly AppPreferences _preferences;
    private readonly Action<VaultSession> _onUnlocked;
    private readonly DispatcherTimer _lockoutTimer = new() { Interval = TimeSpan.FromSeconds(1) };

    private string _username;
    private string _password = "";
    private string _confirmPassword = "";
    private bool _rememberUsername;
    private bool _acceptNoRecovery;
    private bool _isRegisterMode;
    private bool _isLockScreen;
    private bool _isBusy;
    private string? _errorMessage;
    private StrengthResult _strength = StrengthResult.Empty;
    private int _failedAttempts;
    private int _lockoutSeconds;

    public LoginViewModel(
        VaultService vaultService,
        AppPreferences preferences,
        Action<VaultSession> onUnlocked,
        string? username,
        bool isLockScreen,
        bool startInRegisterMode)
    {
        _vaultService = vaultService;
        _preferences = preferences;
        _onUnlocked = onUnlocked;
        _username = username ?? "";
        _rememberUsername = preferences.RememberUsername;
        _isLockScreen = isLockScreen && !string.IsNullOrEmpty(username);
        _isRegisterMode = startInRegisterMode && !_isLockScreen;

        _lockoutTimer.Tick += OnLockoutTick;

        SubmitCommand = new AsyncRelayCommand(SubmitAsync, () => !IsBusy && !IsLockedOut);
        ToggleModeCommand = new RelayCommand(ToggleMode, () => !IsBusy);
        SwitchUserCommand = new RelayCommand(SwitchUser, () => !IsBusy);
    }

    public ICommand SubmitCommand { get; }
    public ICommand ToggleModeCommand { get; }
    public ICommand SwitchUserCommand { get; }

    public string Username
    {
        get => _username;
        set
        {
            if (SetProperty(ref _username, value)) ErrorMessage = null;
        }
    }

    public string Password
    {
        get => _password;
        set
        {
            if (!SetProperty(ref _password, value)) return;
            ErrorMessage = null;
            Strength = IsRegisterMode ? PasswordStrengthEstimator.Evaluate(value) : StrengthResult.Empty;
            OnPropertyChanged(nameof(HasMinLength));
            OnPropertyChanged(nameof(IsStrongEnough));
            OnPropertyChanged(nameof(PasswordsMatch));
        }
    }

    public string ConfirmPassword
    {
        get => _confirmPassword;
        set
        {
            if (SetProperty(ref _confirmPassword, value)) OnPropertyChanged(nameof(PasswordsMatch));
        }
    }

    public bool RememberUsername
    {
        get => _rememberUsername;
        set => SetProperty(ref _rememberUsername, value);
    }

    public bool AcceptNoRecovery
    {
        get => _acceptNoRecovery;
        set => SetProperty(ref _acceptNoRecovery, value);
    }

    public bool IsRegisterMode
    {
        get => _isRegisterMode;
        private set
        {
            if (!SetProperty(ref _isRegisterMode, value)) return;
            Strength = value ? PasswordStrengthEstimator.Evaluate(Password) : StrengthResult.Empty;
            OnPropertyChanged(nameof(Title));
            OnPropertyChanged(nameof(Subtitle));
            OnPropertyChanged(nameof(SubmitText));
            OnPropertyChanged(nameof(ToggleModeText));
            OnPropertyChanged(nameof(IsLoginMode));
        }
    }

    public bool IsLoginMode => !IsRegisterMode;

    public bool IsLockScreen
    {
        get => _isLockScreen;
        private set
        {
            if (!SetProperty(ref _isLockScreen, value)) return;
            OnPropertyChanged(nameof(Title));
            OnPropertyChanged(nameof(Subtitle));
            OnPropertyChanged(nameof(SubmitText));
            OnPropertyChanged(nameof(ShowUsernameField));
        }
    }

    public bool ShowUsernameField => !IsLockScreen;

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (!SetProperty(ref _isBusy, value)) return;
            OnPropertyChanged(nameof(BusyText));
            CommandManager.InvalidateRequerySuggested();
        }
    }

    public string BusyText => IsRegisterMode ? "Creando tu bóveda cifrada…" : "Derivando clave y descifrando…";

    public string? ErrorMessage
    {
        get => _errorMessage;
        private set => SetProperty(ref _errorMessage, value);
    }

    public StrengthResult Strength
    {
        get => _strength;
        private set => SetProperty(ref _strength, value);
    }

    public bool HasMinLength => MasterPasswordPolicy.HasMinLength(Password);
    public bool IsStrongEnough => Strength.Level >= MasterPasswordPolicy.MinStrength && !Strength.IsEmpty;
    public bool PasswordsMatch => Password.Length > 0 && Password == ConfirmPassword;
    public int MinLength => MasterPasswordPolicy.MinLength;

    public bool IsLockedOut => _lockoutSeconds > 0;

    public string LockoutText => $"Demasiados intentos. Espera {_lockoutSeconds} s para volver a intentar.";

    public string Title => IsLockScreen
        ? "Bóveda bloqueada"
        : IsRegisterMode ? "Crea tu bóveda" : "Bienvenido de nuevo";

    public string Subtitle => IsLockScreen
        ? $"Ingresa la contraseña maestra de {Username} para continuar."
        : IsRegisterMode
            ? "Tus contraseñas se cifran y se guardan solo en este equipo."
            : "Ingresa tu usuario y contraseña maestra para abrir tu bóveda.";

    public string SubmitText => IsLockScreen ? "Desbloquear" : IsRegisterMode ? "Crear bóveda" : "Iniciar sesión";

    public string ToggleModeText => IsRegisterMode ? "¿Ya tienes una bóveda? Inicia sesión" : "¿Primera vez? Crea una bóveda nueva";

    private async Task SubmitAsync()
    {
        ErrorMessage = null;
        var username = Username.Trim();
        var password = Password;

        if (IsRegisterMode)
        {
            var error = ValidateRegistration(username);
            if (error is not null)
            {
                ErrorMessage = error;
                return;
            }
        }
        else if (username.Length == 0 || password.Length == 0)
        {
            ErrorMessage = "Escribe tu usuario y tu contraseña maestra.";
            return;
        }

        IsBusy = true;
        try
        {
            var register = IsRegisterMode;
            // Argon2id es costoso a propósito: se ejecuta fuera del hilo de la UI.
            var session = await Task.Run(() => register
                ? _vaultService.Create(username, password)
                : _vaultService.Unlock(username, password));

            _failedAttempts = 0;
            _preferences.RememberUsername = RememberUsername;
            _preferences.LastUsername = RememberUsername ? username : null;
            _preferences.Save();

            Password = "";
            ConfirmPassword = "";
            _onUnlocked(session);
        }
        catch (VaultException ex)
        {
            ErrorMessage = ex.Message;
            if (ex.Error == VaultError.InvalidCredentials) RegisterFailedAttempt();
        }
        catch (Exception ex)
        {
            ErrorMessage = "Ocurrió un error inesperado: " + ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private string? ValidateRegistration(string username)
    {
        var usernameError = VaultStore.ValidateUsername(username);
        if (usernameError is not null) return usernameError;
        if (_vaultService.Store.Exists(username)) return "Ya existe una bóveda con ese usuario. Inicia sesión.";
        if (!HasMinLength) return $"La contraseña maestra debe tener al menos {MinLength} caracteres.";
        if (!IsStrongEnough) return "La contraseña maestra aún no es suficientemente fuerte. Prueba con una frase de 4 o más palabras.";
        if (!PasswordsMatch) return "Las contraseñas no coinciden.";
        if (!AcceptNoRecovery) return "Confirma que entiendes que la contraseña maestra no se puede recuperar.";
        return null;
    }

    /// <summary>Retraso progresivo tras 3 intentos fallidos (2, 4, 8, 16, 30 s).</summary>
    private void RegisterFailedAttempt()
    {
        _failedAttempts++;
        if (_failedAttempts < 3) return;

        _lockoutSeconds = Math.Min(30, 2 << Math.Min(_failedAttempts - 3, 4));
        OnPropertyChanged(nameof(IsLockedOut));
        OnPropertyChanged(nameof(LockoutText));
        _lockoutTimer.Start();
        CommandManager.InvalidateRequerySuggested();
    }

    private void OnLockoutTick(object? sender, EventArgs e)
    {
        _lockoutSeconds--;
        if (_lockoutSeconds <= 0)
        {
            _lockoutSeconds = 0;
            _lockoutTimer.Stop();
            CommandManager.InvalidateRequerySuggested();
        }
        OnPropertyChanged(nameof(IsLockedOut));
        OnPropertyChanged(nameof(LockoutText));
    }

    private void ToggleMode()
    {
        IsRegisterMode = !IsRegisterMode;
        IsLockScreen = false;
        ErrorMessage = null;
        Password = "";
        ConfirmPassword = "";
        AcceptNoRecovery = false;
    }

    private void SwitchUser()
    {
        IsLockScreen = false;
        Username = "";
        Password = "";
        ErrorMessage = null;
    }
}
