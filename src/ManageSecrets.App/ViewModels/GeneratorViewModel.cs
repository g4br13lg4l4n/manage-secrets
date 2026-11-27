using System.Windows.Input;
using ManageSecrets.App.Mvvm;
using ManageSecrets.Core.Passwords;

namespace ManageSecrets.App.ViewModels;

/// <summary>Generador de contraseñas con especificaciones. Se usa como página y dentro del editor.</summary>
public sealed class GeneratorViewModel : ObservableObject
{
    private readonly PasswordGeneratorOptions _options;
    private readonly Action<PasswordGeneratorOptions>? _onOptionsChanged;
    private readonly Action<string>? _onCopy;
    private readonly Action<string>? _onUse;
    private string _generatedPassword = "";
    private string? _errorMessage;
    private StrengthResult _strength = StrengthResult.Empty;

    public GeneratorViewModel(
        PasswordGeneratorOptions options,
        Action<PasswordGeneratorOptions>? onOptionsChanged,
        Action<string>? onCopy,
        Action<string>? onUse)
    {
        _options = options.Clone();
        _onOptionsChanged = onOptionsChanged;
        _onCopy = onCopy;
        _onUse = onUse;

        RegenerateCommand = new RelayCommand(Regenerate);
        CopyCommand = new RelayCommand(() => _onCopy?.Invoke(GeneratedPassword), () => _onCopy is not null && GeneratedPassword.Length > 0);
        UseCommand = new RelayCommand(() => _onUse?.Invoke(GeneratedPassword), () => _onUse is not null && GeneratedPassword.Length > 0);
        ResetSymbolsCommand = new RelayCommand(() => SymbolSet = PasswordGeneratorOptions.DefaultSymbols);

        Regenerate();
    }

    public ICommand RegenerateCommand { get; }
    public ICommand CopyCommand { get; }
    public ICommand UseCommand { get; }
    public ICommand ResetSymbolsCommand { get; }

    public bool IsInline => _onUse is not null;
    public bool CanCopy => _onCopy is not null;

    public int MinLength => PasswordGenerator.MinLength;
    public int MaxLength => PasswordGenerator.MaxLength;

    public int Length
    {
        get => _options.Length;
        set => Update(() => _options.Length = Math.Clamp(value, PasswordGenerator.MinLength, PasswordGenerator.MaxLength));
    }

    public bool IncludeUppercase
    {
        get => _options.IncludeUppercase;
        set => Update(() => _options.IncludeUppercase = value);
    }

    public bool IncludeLowercase
    {
        get => _options.IncludeLowercase;
        set => Update(() => _options.IncludeLowercase = value);
    }

    public bool IncludeDigits
    {
        get => _options.IncludeDigits;
        set => Update(() => _options.IncludeDigits = value);
    }

    public bool IncludeSymbols
    {
        get => _options.IncludeSymbols;
        set => Update(() => _options.IncludeSymbols = value);
    }

    public bool ExcludeAmbiguous
    {
        get => _options.ExcludeAmbiguous;
        set => Update(() => _options.ExcludeAmbiguous = value);
    }

    public int MinDigits
    {
        get => _options.MinDigits;
        set => Update(() => _options.MinDigits = Math.Clamp(value, 0, PasswordGenerator.MaxMinimumPerClass));
    }

    public int MinSymbols
    {
        get => _options.MinSymbols;
        set => Update(() => _options.MinSymbols = Math.Clamp(value, 0, PasswordGenerator.MaxMinimumPerClass));
    }

    public string SymbolSet
    {
        get => _options.SymbolSet;
        set => Update(() => _options.SymbolSet = value ?? "");
    }

    public string ExcludedCharacters
    {
        get => _options.ExcludedCharacters;
        set => Update(() => _options.ExcludedCharacters = value ?? "");
    }

    public string GeneratedPassword
    {
        get => _generatedPassword;
        private set => SetProperty(ref _generatedPassword, value);
    }

    public string? ErrorMessage
    {
        get => _errorMessage;
        private set => SetProperty(ref _errorMessage, value);
    }

    public StrengthResult Strength
    {
        get => _strength;
        private set => SetProperty(ref _strength, value);
    }

    public void Regenerate()
    {
        var error = PasswordGenerator.Validate(_options);
        ErrorMessage = error;
        if (error is not null)
        {
            GeneratedPassword = "";
            Strength = StrengthResult.Empty;
        }
        else
        {
            GeneratedPassword = PasswordGenerator.Generate(_options);
            Strength = StrengthResult.FromEntropy(PasswordGenerator.EstimateEntropyBits(_options));
        }
        CommandManager.InvalidateRequerySuggested();
    }

    private void Update(Action change)
    {
        change();
        OnAllPropertiesChanged();
        Regenerate();
        _onOptionsChanged?.Invoke(_options.Clone());
    }
}
