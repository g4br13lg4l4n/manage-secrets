using System.Windows;
using System.Windows.Markup;
using System.Windows.Threading;
using ManageSecrets.App.Services;
using ManageSecrets.App.ViewModels;
using ManageSecrets.Core.Vault;

namespace ManageSecrets.App;

public partial class App : Application
{
    private const string SingleInstanceMutexName = @"Local\ManageSecrets.SingleInstance";
    private Mutex? _singleInstanceMutex;
    private ShellViewModel? _shell;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Una sola instancia: dos ventanas editando la misma bóveda podrían sobrescribirse entre sí.
        _singleInstanceMutex = new Mutex(initiallyOwned: true, SingleInstanceMutexName, out var createdNew);
        if (!createdNew)
        {
            MessageBox.Show("ManageSecrets ya está abierto en este equipo.", "ManageSecrets",
                MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown();
            return;
        }

        // Fechas y números en español (formato de StringFormat en XAML).
        FrameworkElement.LanguageProperty.OverrideMetadata(
            typeof(FrameworkElement),
            new FrameworkPropertyMetadata(XmlLanguage.GetLanguage("es-MX")));

        DispatcherUnhandledException += OnDispatcherUnhandledException;

        var store = new VaultStore(VaultStore.DefaultRootDirectory);
        var vaultService = new VaultService(store);
        var preferences = AppPreferences.Load(store.RootDirectory);

        _shell = new ShellViewModel(vaultService, preferences, new ClipboardService(), new AutoLockService());

        var window = new MainWindow(_shell);
        MainWindow = window;
        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _shell?.Dispose();
        if (_singleInstanceMutex is not null)
        {
            try { _singleInstanceMutex.ReleaseMutex(); } catch (ApplicationException) { }
            _singleInstanceMutex.Dispose();
        }
        base.OnExit(e);
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        // Por seguridad, ante un error inesperado se bloquea la bóveda en lugar de seguir con un estado dudoso.
        try { _shell?.Lock(); } catch { /* el mensaje siguiente informa al usuario */ }
        MessageBox.Show(
            "Ocurrió un error inesperado y la bóveda se bloqueó por seguridad.\n\n" + e.Exception.Message,
            "ManageSecrets", MessageBoxButton.OK, MessageBoxImage.Warning);
        e.Handled = true;
    }
}
