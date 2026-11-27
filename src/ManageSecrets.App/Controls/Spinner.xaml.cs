using System.Windows.Controls;

namespace ManageSecrets.App.Controls;

/// <summary>Indicador de actividad (p. ej. mientras Argon2id deriva la clave).</summary>
public partial class Spinner : UserControl
{
    public Spinner()
    {
        InitializeComponent();
    }
}
