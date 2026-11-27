using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using ManageSecrets.App.Services;
using ManageSecrets.App.ViewModels;

namespace ManageSecrets.App;

public partial class MainWindow : Window
{
    private readonly ShellViewModel _shell;
    private bool _excludeFromCapture;

    public MainWindow(ShellViewModel shell)
    {
        InitializeComponent();
        _shell = shell;
        DataContext = shell;

        shell.ScreenCaptureProtectionChanged += (_, exclude) =>
        {
            _excludeFromCapture = exclude;
            ApplyCaptureProtection();
        };

        SourceInitialized += (_, _) =>
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            var background = (TryFindResource("Bg0Color") as Color?) ?? Color.FromRgb(0x0E, 0x10, 0x15);
            NativeMethods.ApplyDarkTitleBar(hwnd, background);
            ApplyCaptureProtection();
        };

        StateChanged += (_, _) =>
        {
            if (WindowState == WindowState.Minimized) _shell.OnWindowMinimized();
        };
    }

    private void ApplyCaptureProtection()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        NativeMethods.SetExcludeFromCapture(hwnd, _excludeFromCapture);
    }
}
