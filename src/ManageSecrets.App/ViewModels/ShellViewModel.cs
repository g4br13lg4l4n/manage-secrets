using ManageSecrets.App.Mvvm;
using ManageSecrets.App.Services;
using ManageSecrets.Core.Models;
using ManageSecrets.Core.Vault;

namespace ManageSecrets.App.ViewModels;

/// <summary>Raíz de la app: alterna entre la pantalla de acceso y la bóveda, y coordina el bloqueo.</summary>
public sealed class ShellViewModel : ObservableObject, IDisposable
{
    private readonly VaultService _vaultService;
    private readonly AppPreferences _preferences;
    private readonly ClipboardService _clipboard;
    private readonly AutoLockService _autoLock;
    private object? _currentView;
    private string _windowTitle = "ManageSecrets";

    public ShellViewModel(VaultService vaultService, AppPreferences preferences, ClipboardService clipboard, AutoLockService autoLock)
    {
        _vaultService = vaultService;
        _preferences = preferences;
        _clipboard = clipboard;
        _autoLock = autoLock;
        _autoLock.LockRequested += OnLockRequested;

        ShowLogin(preferences.RememberUsername ? preferences.LastUsername : null, isLockScreen: false);
    }

    /// <summary>Se dispara cuando cambia la preferencia de ocultar la ventana en capturas de pantalla.</summary>
    public event EventHandler<bool>? ScreenCaptureProtectionChanged;

    public object? CurrentView
    {
        get => _currentView;
        private set => SetProperty(ref _currentView, value);
    }

    public string WindowTitle
    {
        get => _windowTitle;
        private set => SetProperty(ref _windowTitle, value);
    }

    public void Lock()
    {
        if (CurrentView is not VaultViewModel vault) return;

        var username = vault.Username;
        _autoLock.Stop();
        _clipboard.ClearIfOwned();
        vault.Dispose();

        ShowLogin(username, isLockScreen: true);

        // Best effort: acorta la vida en memoria de las cadenas descifradas que ya no se referencian.
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
    }

    public void OnWindowMinimized()
    {
        if (CurrentView is VaultViewModel vault && vault.Settings.LockOnMinimize)
            Lock();
    }

    private void ShowLogin(string? username, bool isLockScreen)
    {
        var startInRegister = !_vaultService.Store.AnyVaultExists();
        CurrentView = new LoginViewModel(_vaultService, _preferences, OnUnlocked, username, isLockScreen, startInRegister);
        WindowTitle = "ManageSecrets";
        ScreenCaptureProtectionChanged?.Invoke(this, false);
    }

    private void OnUnlocked(VaultSession session)
    {
        var vault = new VaultViewModel(session, _clipboard, Lock, ApplySettings);
        CurrentView = vault;
        WindowTitle = $"ManageSecrets — {session.Username}";
        ApplySettings(session.Data.Settings);
    }

    private void ApplySettings(VaultSettings settings)
    {
        _autoLock.Configure(settings.AutoLockMinutes, settings.LockOnSessionLock);
        ScreenCaptureProtectionChanged?.Invoke(this, settings.HideFromScreenCapture);
    }

    private void OnLockRequested(object? sender, EventArgs e) => Lock();

    public void Dispose()
    {
        _autoLock.LockRequested -= OnLockRequested;
        _autoLock.Dispose();
        _clipboard.ClearIfOwned();
        _clipboard.Dispose();
        (CurrentView as IDisposable)?.Dispose();
    }
}
