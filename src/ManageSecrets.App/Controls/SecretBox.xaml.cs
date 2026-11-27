using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace ManageSecrets.App.Controls;

/// <summary>
/// Campo de contraseña con botón para mostrar/ocultar, texto de ayuda y aviso de Bloq Mayús.
/// </summary>
public partial class SecretBox : UserControl
{
    public static readonly DependencyProperty PasswordProperty = DependencyProperty.Register(
        nameof(Password), typeof(string), typeof(SecretBox),
        new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnPasswordChanged)
        {
            DefaultUpdateSourceTrigger = System.Windows.Data.UpdateSourceTrigger.PropertyChanged,
        });

    public static readonly DependencyProperty PlaceholderProperty = DependencyProperty.Register(
        nameof(Placeholder), typeof(string), typeof(SecretBox), new PropertyMetadata(""));

    public static readonly DependencyProperty ShowCapsLockWarningProperty = DependencyProperty.Register(
        nameof(ShowCapsLockWarning), typeof(bool), typeof(SecretBox), new PropertyMetadata(true));

    private bool _syncing;

    public SecretBox()
    {
        InitializeComponent();
        PreviewKeyDown += (_, _) => UpdateCapsWarning();
        PreviewKeyUp += (_, _) => UpdateCapsWarning();
        IsKeyboardFocusWithinChanged += (_, _) => UpdateCapsWarning();
        UpdatePlaceholder();
    }

    public string Password
    {
        get => (string)GetValue(PasswordProperty);
        set => SetValue(PasswordProperty, value);
    }

    public string Placeholder
    {
        get => (string)GetValue(PlaceholderProperty);
        set => SetValue(PlaceholderProperty, value);
    }

    public bool ShowCapsLockWarning
    {
        get => (bool)GetValue(ShowCapsLockWarningProperty);
        set => SetValue(ShowCapsLockWarningProperty, value);
    }

    /// <summary>Lleva el foco al campo visible.</summary>
    public void FocusInput()
    {
        Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
        {
            var target = RevealToggle.IsChecked == true ? (Control)VisibleBox : HiddenBox;
            target.Focus();
            Keyboard.Focus(target);
        }));
    }

    private static void OnPasswordChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
        ((SecretBox)d).SyncFromProperty(e.NewValue as string ?? "");

    private void SyncFromProperty(string value)
    {
        if (_syncing || HiddenBox is null) return;
        _syncing = true;
        if (HiddenBox.Password != value) HiddenBox.Password = value;
        if (VisibleBox.Text != value) VisibleBox.Text = value;
        _syncing = false;
        UpdatePlaceholder();
    }

    private void HiddenBox_PasswordChanged(object sender, RoutedEventArgs e)
    {
        if (_syncing) return;
        _syncing = true;
        var value = HiddenBox.Password;
        VisibleBox.Text = value;
        Password = value;
        _syncing = false;
        UpdatePlaceholder();
    }

    private void VisibleBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_syncing) return;
        _syncing = true;
        var value = VisibleBox.Text;
        HiddenBox.Password = value;
        Password = value;
        _syncing = false;
        UpdatePlaceholder();
    }

    private void RevealToggle_Changed(object sender, RoutedEventArgs e)
    {
        var reveal = RevealToggle.IsChecked == true;
        VisibleBox.Visibility = reveal ? Visibility.Visible : Visibility.Collapsed;
        HiddenBox.Visibility = reveal ? Visibility.Collapsed : Visibility.Visible;

        if (reveal)
        {
            VisibleBox.Focus();
            VisibleBox.CaretIndex = VisibleBox.Text.Length;
        }
        else
        {
            HiddenBox.Focus();
        }
    }

    private void UpdatePlaceholder()
    {
        if (PlaceholderText is null) return;
        PlaceholderText.Visibility = string.IsNullOrEmpty(HiddenBox.Password) ? Visibility.Visible : Visibility.Collapsed;
    }

    private void UpdateCapsWarning()
    {
        var show = ShowCapsLockWarning && IsKeyboardFocusWithin && Keyboard.IsKeyToggled(Key.CapsLock);
        CapsWarning.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
    }
}
