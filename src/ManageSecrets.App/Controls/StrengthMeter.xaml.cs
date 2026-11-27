using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ManageSecrets.Core.Passwords;

namespace ManageSecrets.App.Controls;

/// <summary>Barra de 4 segmentos + etiqueta + entropía estimada + primer consejo.</summary>
public partial class StrengthMeter : UserControl
{
    public static readonly DependencyProperty ResultProperty = DependencyProperty.Register(
        nameof(Result), typeof(StrengthResult), typeof(StrengthMeter),
        new PropertyMetadata(StrengthResult.Empty, (d, _) => ((StrengthMeter)d).Render()));

    public static readonly DependencyProperty ShowDetailsProperty = DependencyProperty.Register(
        nameof(ShowDetails), typeof(bool), typeof(StrengthMeter),
        new PropertyMetadata(true, (d, _) => ((StrengthMeter)d).Render()));

    public static readonly DependencyProperty ShowWarningProperty = DependencyProperty.Register(
        nameof(ShowWarning), typeof(bool), typeof(StrengthMeter),
        new PropertyMetadata(false, (d, _) => ((StrengthMeter)d).Render()));

    public StrengthMeter()
    {
        InitializeComponent();
        Render();
    }

    public StrengthResult? Result
    {
        get => (StrengthResult?)GetValue(ResultProperty);
        set => SetValue(ResultProperty, value);
    }

    public bool ShowDetails
    {
        get => (bool)GetValue(ShowDetailsProperty);
        set => SetValue(ShowDetailsProperty, value);
    }

    public bool ShowWarning
    {
        get => (bool)GetValue(ShowWarningProperty);
        set => SetValue(ShowWarningProperty, value);
    }

    private void Render()
    {
        if (Segment0 is null) return;

        var result = Result ?? StrengthResult.Empty;
        var segments = new[] { Segment0, Segment1, Segment2, Segment3 };
        var empty = GetBrush("StrengthEmptyBrush");

        if (result.IsEmpty)
        {
            foreach (var s in segments) s.Background = empty;
            DetailsRow.Visibility = Visibility.Collapsed;
            WarningText.Visibility = Visibility.Collapsed;
            return;
        }

        var lit = Math.Max(1, result.Score);
        var color = GetBrush($"Strength{result.Score}Brush");
        for (var i = 0; i < segments.Length; i++)
            segments[i].Background = i < lit ? color : empty;

        DetailsRow.Visibility = ShowDetails ? Visibility.Visible : Visibility.Collapsed;
        LabelText.Text = result.Label;
        LabelText.Foreground = color;
        EntropyText.Text = string.Format(CultureInfo.CurrentCulture, "≈ {0:0} bits de entropía", result.EntropyBits);

        var warning = result.Warnings.FirstOrDefault();
        WarningText.Text = warning ?? "";
        WarningText.Visibility = ShowWarning && warning is not null ? Visibility.Visible : Visibility.Collapsed;
    }

    private Brush GetBrush(string key) => TryFindResource(key) as Brush ?? Brushes.Gray;
}
