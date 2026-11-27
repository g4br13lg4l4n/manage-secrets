using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using ManageSecrets.App.ViewModels;

namespace ManageSecrets.App.Views;

public partial class VaultView : UserControl
{
    private VaultViewModel? _viewModel;

    public VaultView()
    {
        InitializeComponent();
        PreviewKeyDown += OnPreviewKeyDown;
        Loaded += (_, _) => FocusList();
        DataContextChanged += OnDataContextChanged;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (_viewModel is not null) _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        _viewModel = e.NewValue as VaultViewModel;
        if (_viewModel is not null) _viewModel.PropertyChanged += OnViewModelPropertyChanged;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(VaultViewModel.SelectedEntry) && _viewModel?.SelectedEntry is { } entry)
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => EntriesList.ScrollIntoView(entry)));
        }
        else if (e.PropertyName == nameof(VaultViewModel.Dialog) && _viewModel?.Dialog is not null)
        {
            // El foco pasa al diálogo para que el teclado no siga escribiendo detrás de él.
            Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
            {
                DialogCancelButton.Focus();
                Keyboard.Focus(DialogCancelButton);
            }));
        }
        else if (e.PropertyName == nameof(VaultViewModel.IsEditing) && _viewModel is { IsEditing: false })
        {
            // Al cerrar el editor, el foco vuelve a la lista para seguir con el teclado.
            FocusList();
        }
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control && _viewModel is { IsEntriesPage: true, IsEditing: false })
        {
            SearchBox.Focus();
            SearchBox.SelectAll();
            e.Handled = true;
        }
        else if (e.Key == Key.Down && SearchBox.IsKeyboardFocused)
        {
            // Desde la búsqueda, flecha abajo salta a los resultados.
            FocusList();
            e.Handled = true;
        }
    }

    private void FocusList()
    {
        Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
        {
            if (_viewModel is not { IsEntriesPage: true }) return;
            var index = EntriesList.SelectedIndex < 0 ? 0 : EntriesList.SelectedIndex;
            if (EntriesList.Items.Count == 0)
            {
                EntriesList.Focus();
                return;
            }
            if (EntriesList.ItemContainerGenerator.ContainerFromIndex(index) is ListBoxItem item)
                item.Focus();
            else
                EntriesList.Focus();
        }));
    }
}
