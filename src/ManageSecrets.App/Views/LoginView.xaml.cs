using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using ManageSecrets.App.ViewModels;

namespace ManageSecrets.App.Views;

public partial class LoginView : UserControl
{
    public LoginView()
    {
        InitializeComponent();
        Loaded += (_, _) => FocusFirstField();
        DataContextChanged += (_, _) => FocusFirstField();
    }

    /// <summary>Si el usuario ya está escrito (o es la pantalla de bloqueo), el foco va directo a la contraseña.</summary>
    private void FocusFirstField()
    {
        if (DataContext is not LoginViewModel vm) return;
        Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
        {
            if (vm.ShowUsernameField && string.IsNullOrWhiteSpace(vm.Username))
            {
                UsernameBox.Focus();
                Keyboard.Focus(UsernameBox);
            }
            else
            {
                MasterPasswordBox.FocusInput();
            }
        }));
    }
}
