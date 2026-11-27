using System.Windows.Input;
using ManageSecrets.App.Mvvm;
using ManageSecrets.App.Services;
using ManageSecrets.Core.Models;
using ManageSecrets.Core.Passwords;

namespace ManageSecrets.App.ViewModels;

/// <summary>Formulario para crear o editar una entrada. Trabaja sobre una copia: nada se guarda hasta "Guardar".</summary>
public sealed class EntryEditorViewModel : ObservableObject
{
    private readonly PasswordGeneratorOptions _generatorOptions;
    private readonly Action<PasswordGeneratorOptions> _onGeneratorOptionsChanged;
    private string _title;
    private string _username;
    private string _password;
    private string _url;
    private string _notes;
    private EntryCategory _category;
    private bool _isFavorite;
    private string? _titleError;
    private StrengthResult _strength;
    private bool _isGeneratorOpen;
    private GeneratorViewModel? _generator;

    public EntryEditorViewModel(
        VaultEntry? existing,
        EntryCategory defaultCategory,
        PasswordGeneratorOptions generatorOptions,
        Action<PasswordGeneratorOptions> onGeneratorOptionsChanged)
    {
        Existing = existing;
        _generatorOptions = generatorOptions;
        _onGeneratorOptionsChanged = onGeneratorOptionsChanged;

        _title = existing?.Title ?? "";
        _username = existing?.Username ?? "";
        _password = existing?.Password ?? "";
        _url = existing?.Url ?? "";
        _notes = existing?.Notes ?? "";
        _category = existing?.Category ?? defaultCategory;
        _isFavorite = existing?.IsFavorite ?? false;
        _strength = PasswordStrengthEstimator.Evaluate(_password);

        OpenGeneratorCommand = new RelayCommand(OpenGenerator);
    }

    public VaultEntry? Existing { get; }

    public bool IsNew => Existing is null;

    public string HeaderText => IsNew ? "Nueva entrada" : "Editar entrada";

    public IReadOnlyList<CategoryInfo> Categories => Services.Categories.All;

    public ICommand OpenGeneratorCommand { get; }

    public string Title
    {
        get => _title;
        set
        {
            if (SetProperty(ref _title, value) && !string.IsNullOrWhiteSpace(value)) TitleError = null;
        }
    }

    public string Username
    {
        get => _username;
        set => SetProperty(ref _username, value);
    }

    public string Password
    {
        get => _password;
        set
        {
            if (SetProperty(ref _password, value)) Strength = PasswordStrengthEstimator.Evaluate(value);
        }
    }

    public string Url
    {
        get => _url;
        set => SetProperty(ref _url, value);
    }

    public string Notes
    {
        get => _notes;
        set => SetProperty(ref _notes, value);
    }

    public EntryCategory Category
    {
        get => _category;
        set => SetProperty(ref _category, value);
    }

    public bool IsFavorite
    {
        get => _isFavorite;
        set => SetProperty(ref _isFavorite, value);
    }

    public string? TitleError
    {
        get => _titleError;
        private set => SetProperty(ref _titleError, value);
    }

    public StrengthResult Strength
    {
        get => _strength;
        private set => SetProperty(ref _strength, value);
    }

    public bool IsGeneratorOpen
    {
        get => _isGeneratorOpen;
        set => SetProperty(ref _isGeneratorOpen, value);
    }

    public GeneratorViewModel? Generator
    {
        get => _generator;
        private set => SetProperty(ref _generator, value);
    }

    /// <summary>Hay cambios sin guardar respecto al original (o algo escrito en una entrada nueva).</summary>
    public bool IsDirty => Existing is null
        ? !(string.IsNullOrEmpty(Title) && string.IsNullOrEmpty(Username) && string.IsNullOrEmpty(Password)
            && string.IsNullOrEmpty(Url) && string.IsNullOrEmpty(Notes))
        : Title != Existing.Title || Username != Existing.Username || Password != Existing.Password
            || Url != Existing.Url || Notes != Existing.Notes || Category != Existing.Category || IsFavorite != Existing.IsFavorite;

    public bool Validate()
    {
        if (string.IsNullOrWhiteSpace(Title))
        {
            TitleError = "El título es obligatorio.";
            return false;
        }
        return true;
    }

    public VaultEntry CreateEntry(DateTimeOffset now)
    {
        var entry = new VaultEntry { CreatedAt = now, PasswordChangedAt = now };
        ApplyTo(entry, now);
        return entry;
    }

    public void ApplyTo(VaultEntry entry, DateTimeOffset now)
    {
        entry.Title = Title.Trim();
        entry.Username = Username.Trim();
        entry.Url = Url.Trim();
        entry.Notes = Notes;
        entry.Category = Category;
        entry.IsFavorite = IsFavorite;
        entry.SetPassword(Password, now);
        entry.ModifiedAt = now;
    }

    private void OpenGenerator()
    {
        Generator ??= new GeneratorViewModel(
            _generatorOptions,
            _onGeneratorOptionsChanged,
            onCopy: null,
            onUse: generated =>
            {
                Password = generated;
                IsGeneratorOpen = false;
            });
        Generator.Regenerate();
        IsGeneratorOpen = true;
    }
}
