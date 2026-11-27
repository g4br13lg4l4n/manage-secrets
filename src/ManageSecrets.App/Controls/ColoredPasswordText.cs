using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace ManageSecrets.App.Controls;

/// <summary>
/// Muestra una contraseña coloreando números y símbolos para distinguir caracteres parecidos
/// (patrón usado por Bitwarden y 1Password).
/// </summary>
public sealed class ColoredPasswordText : TextBlock
{
    public static readonly DependencyProperty SecretProperty = DependencyProperty.Register(
        nameof(Secret), typeof(string), typeof(ColoredPasswordText),
        new PropertyMetadata("", (d, _) => ((ColoredPasswordText)d).Rebuild()));

    public ColoredPasswordText()
    {
        Loaded += (_, _) => Rebuild();
    }

    public string Secret
    {
        get => (string)GetValue(SecretProperty);
        set => SetValue(SecretProperty, value);
    }

    private void Rebuild()
    {
        Inlines.Clear();
        var text = Secret;
        if (string.IsNullOrEmpty(text)) return;

        var digitBrush = TryFindResource("PwdDigitBrush") as Brush;
        var symbolBrush = TryFindResource("PwdSymbolBrush") as Brush;

        var start = 0;
        while (start < text.Length)
        {
            var kind = KindOf(text[start]);
            var end = start + 1;
            while (end < text.Length && KindOf(text[end]) == kind) end++;

            var run = new Run(text[start..end]);
            if (kind == 1 && digitBrush is not null) run.Foreground = digitBrush;
            else if (kind == 2 && symbolBrush is not null) run.Foreground = symbolBrush;
            Inlines.Add(run);

            start = end;
        }
    }

    private static int KindOf(char c) => char.IsDigit(c) ? 1 : char.IsLetter(c) ? 0 : 2;
}
