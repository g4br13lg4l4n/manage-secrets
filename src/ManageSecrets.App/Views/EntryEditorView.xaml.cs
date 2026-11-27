using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using ManageSecrets.App.ViewModels;

namespace ManageSecrets.App.Views;

public partial class EntryEditorView : UserControl
{
    public EntryEditorView()
    {
        InitializeComponent();
        DataContextChanged += (_, e) =>
        {
            if (e.NewValue is not EntryEditorViewModel) return;
            // Al abrir el editor, el foco va al título (y se selecciona para reemplazarlo rápido).
            Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
            {
                TitleBox.Focus();
                Keyboard.Focus(TitleBox);
                TitleBox.SelectAll();
            }));
        };
    }
}
