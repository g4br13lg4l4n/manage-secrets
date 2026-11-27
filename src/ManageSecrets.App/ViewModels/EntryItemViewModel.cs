using ManageSecrets.App.Mvvm;
using ManageSecrets.App.Services;
using ManageSecrets.Core.Models;
using ManageSecrets.Core.Passwords;

namespace ManageSecrets.App.ViewModels;

/// <summary>Entrada de la bóveda tal como se muestra en la lista y en el panel de detalle.</summary>
public sealed class EntryItemViewModel : ObservableObject
{
    private EntryIssues _issues = EntryIssues.None;
    private bool _isPasswordRevealed;
    private StrengthResult _strength;

    public EntryItemViewModel(VaultEntry model)
    {
        Model = model;
        _strength = PasswordStrengthEstimator.Evaluate(model.Password);
    }

    public VaultEntry Model { get; }

    public Guid Id => Model.Id;
    public string Title => Model.Title;
    public string Username => Model.Username;
    public string Password => Model.Password;
    public string Url => Model.Url;
    public string Notes => Model.Notes;
    public EntryCategory Category => Model.Category;
    public bool IsFavorite => Model.IsFavorite;
    public DateTimeOffset CreatedAt => Model.CreatedAt;
    public DateTimeOffset ModifiedAt => Model.ModifiedAt;
    public DateTimeOffset PasswordChangedAt => Model.PasswordChangedAt;
    public IReadOnlyList<PasswordHistoryItem> PasswordHistory => Model.PasswordHistory;

    public bool HasUsername => !string.IsNullOrEmpty(Username);
    public bool HasPassword => !string.IsNullOrEmpty(Password);
    public bool HasUrl => !string.IsNullOrWhiteSpace(Url);
    public bool HasNotes => !string.IsNullOrWhiteSpace(Notes);
    public bool HasHistory => Model.PasswordHistory.Count > 0;
    public string HistoryHeader => $"Contraseñas anteriores ({Model.PasswordHistory.Count})";

    public string CategoryLabel => Categories.Get(Category).ShortLabel;
    public string CategoryGlyph => Categories.Get(Category).Glyph;

    public string DisplayUrl
    {
        get
        {
            var url = Url.Trim();
            foreach (var prefix in new[] { "https://", "http://" })
                if (url.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) url = url[prefix.Length..];
            if (url.StartsWith("www.", StringComparison.OrdinalIgnoreCase)) url = url[4..];
            return url.TrimEnd('/');
        }
    }

    public string Subtitle => HasUsername ? Username : HasUrl ? DisplayUrl : CategoryLabel;

    public StrengthResult Strength => _strength;

    public EntryIssues Issues
    {
        get => _issues;
        set
        {
            if (!SetProperty(ref _issues, value)) return;
            OnPropertyChanged(nameof(HasRiskIssue));
            OnPropertyChanged(nameof(IsWeak));
            OnPropertyChanged(nameof(IsReused));
            OnPropertyChanged(nameof(IsOld));
            OnPropertyChanged(nameof(ReusedText));
        }
    }

    /// <summary>Débil o repetida: se marca con un punto rojo en la lista.</summary>
    public bool HasRiskIssue => Issues.IsWeak || Issues.IsReused;
    public bool IsWeak => Issues.IsWeak;
    public bool IsReused => Issues.IsReused;
    public bool IsOld => Issues.IsOld;

    public string ReusedText => Issues.ReusedWith == 1
        ? "Esta contraseña también se usa en otra entrada. Si una se filtra, ambas cuentas quedan expuestas."
        : $"Esta contraseña se repite en {Issues.ReusedWith} entradas más. Si una se filtra, todas quedan expuestas.";

    public bool IsPasswordRevealed
    {
        get => _isPasswordRevealed;
        set => SetProperty(ref _isPasswordRevealed, value);
    }

    /// <summary>Vuelve a leer el modelo tras editarlo.</summary>
    public void Refresh()
    {
        _strength = PasswordStrengthEstimator.Evaluate(Model.Password);
        OnAllPropertiesChanged();
    }
}
