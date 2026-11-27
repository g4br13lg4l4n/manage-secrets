using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Threading;
using ManageSecrets.App.Mvvm;
using ManageSecrets.App.Services;
using ManageSecrets.Core;
using ManageSecrets.Core.Models;
using ManageSecrets.Core.Passwords;
using ManageSecrets.Core.Vault;

namespace ManageSecrets.App.ViewModels;

/// <summary>Bóveda desbloqueada: navegación, lista, detalle, editor, generador y configuración.</summary>
public sealed class VaultViewModel : ObservableObject, IDisposable
{
    private const string GroupVault = "BÓVEDA";
    private const string GroupCategories = "CATEGORÍAS";
    private const string GroupTools = "HERRAMIENTAS";

    private readonly VaultSession _session;
    private readonly ClipboardService _clipboard;
    private readonly Action _lock;
    private readonly Action<VaultSettings> _applySettings;
    private readonly DispatcherTimer _toastTimer = new() { Interval = TimeSpan.FromSeconds(3.5) };
    private readonly DispatcherTimer _saveTimer = new() { Interval = TimeSpan.FromMilliseconds(700) };
    private readonly ListCollectionView _entriesView;

    private NavItemViewModel _selectedNav;
    private string _searchText = "";
    private EntryItemViewModel? _selectedEntry;
    private EntryEditorViewModel? _editor;
    private ConfirmDialogViewModel? _dialog;
    private SecurityReport _report;
    private string? _toastMessage;
    private bool _toastIsError;
    private bool _isToastVisible;
    private string? _clipboardStatus;
    private bool _disposed;

    public VaultViewModel(VaultSession session, ClipboardService clipboard, Action lockAction, Action<VaultSettings> applySettings)
    {
        _session = session;
        _clipboard = clipboard;
        _lock = lockAction;
        _applySettings = applySettings;

        // La navegación va primero: el filtro de la lista la consulta en cuanto se asigna.
        NavItems = new ObservableCollection<NavItemViewModel>(BuildNavigation());
        NavView = new ListCollectionView(NavItems);
        NavView.GroupDescriptions.Add(new PropertyGroupDescription(nameof(NavItemViewModel.Group)));
        _selectedNav = NavItems[0];

        Entries = new ObservableCollection<EntryItemViewModel>(session.Data.Entries.Select(e => new EntryItemViewModel(e)));
        _entriesView = new ListCollectionView(Entries)
        {
            CustomSort = new EntryComparer(),
            Filter = FilterEntry,
        };

        Generator = new GeneratorViewModel(
            session.Data.Settings.Generator,
            OnGeneratorOptionsChanged,
            onCopy: text => CopyToClipboard(text, "Contraseña"),
            onUse: null);

        SettingsPage = new SettingsViewModel(session, OnSettingsChanged, ShowToast);

        _report = SecurityAnalyzer.Analyze(session.Data.Entries, DateTimeOffset.Now);

        _toastTimer.Tick += (_, _) =>
        {
            _toastTimer.Stop();
            IsToastVisible = false;
        };
        _saveTimer.Tick += (_, _) =>
        {
            _saveTimer.Stop();
            Persist();
        };
        _clipboard.CountdownChanged += OnClipboardCountdown;

        NewEntryCommand = new RelayCommand(NewEntry);
        EditEntryCommand = new RelayCommand(EditEntry, () => SelectedEntry is not null && !IsEditing);
        DeleteEntryCommand = new RelayCommand(p => DeleteEntry(Resolve(p)), p => Resolve(p) is not null && !IsEditing && Dialog is null);
        ToggleFavoriteCommand = new RelayCommand(p => ToggleFavorite(Resolve(p)), p => Resolve(p) is not null);
        CopyUsernameCommand = new RelayCommand(p => CopyToClipboard(Resolve(p)?.Username, "Usuario"), p => Resolve(p)?.HasUsername == true && !IsEditing);
        CopyPasswordCommand = new RelayCommand(p => CopyToClipboard(Resolve(p)?.Password, "Contraseña"), p => Resolve(p)?.HasPassword == true && !IsEditing);
        CopyUrlCommand = new RelayCommand(p => CopyToClipboard(Resolve(p)?.Url, "Sitio web"), p => Resolve(p)?.HasUrl == true);
        CopyHistoryPasswordCommand = new RelayCommand(p => CopyToClipboard((p as PasswordHistoryItem)?.Password, "Contraseña anterior"));
        OpenUrlCommand = new RelayCommand(p => OpenUrl(Resolve(p)), p => Resolve(p)?.HasUrl == true && !IsEditing);
        ToggleRevealCommand = new RelayCommand(p =>
        {
            if (Resolve(p) is { } entry) entry.IsPasswordRevealed = !entry.IsPasswordRevealed;
        });
        SaveEditorCommand = new RelayCommand(SaveEditor, () => IsEditing);
        CancelEditorCommand = new RelayCommand(CancelEditor, () => IsEditing);
        LockCommand = new RelayCommand(() => _lock());
        ShowGeneratorCommand = new RelayCommand(() => SelectNav(NavKind.Generator), () => !IsEditing);
        EscapeCommand = new RelayCommand(OnEscape);
        ClearSearchCommand = new RelayCommand(() => SearchText = "");

        RefreshAnalysis();
        SelectedEntry = _entriesView.Cast<EntryItemViewModel>().FirstOrDefault();
    }

    // ---------------------------------------------------------------- Colecciones y estado

    public ObservableCollection<EntryItemViewModel> Entries { get; }
    public ICollectionView EntriesView => _entriesView;
    public ObservableCollection<NavItemViewModel> NavItems { get; }
    public ListCollectionView NavView { get; }
    public GeneratorViewModel Generator { get; }
    public SettingsViewModel SettingsPage { get; }

    public VaultSettings Settings => _session.Data.Settings;

    public string Username => _session.Username;

    public NavItemViewModel SelectedNav
    {
        get => _selectedNav;
        set
        {
            if (value is null || ReferenceEquals(value, _selectedNav)) return;
            _selectedNav = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsEntriesPage));
            OnPropertyChanged(nameof(IsGeneratorPage));
            OnPropertyChanged(nameof(IsSettingsPage));
            OnPropertyChanged(nameof(IsSecurityNav));
            RefreshView();
            if (value.Kind == NavKind.Generator) Generator.Regenerate();
        }
    }

    public bool IsEntriesPage => SelectedNav.Kind is not (NavKind.Generator or NavKind.Settings);
    public bool IsGeneratorPage => SelectedNav.Kind == NavKind.Generator;
    public bool IsSettingsPage => SelectedNav.Kind == NavKind.Settings;
    public bool IsSecurityNav => SelectedNav.Kind == NavKind.Security;

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetProperty(ref _searchText, value ?? "")) RefreshView();
        }
    }

    public EntryItemViewModel? SelectedEntry
    {
        get => _selectedEntry;
        set
        {
            var previous = _selectedEntry;
            if (!SetProperty(ref _selectedEntry, value)) return;
            if (previous is not null) previous.IsPasswordRevealed = false; // nunca dejar una contraseña a la vista al cambiar
            OnPropertyChanged(nameof(ShowDetail));
            OnPropertyChanged(nameof(ShowDetailEmptyState));
        }
    }

    public EntryEditorViewModel? Editor
    {
        get => _editor;
        private set
        {
            if (!SetProperty(ref _editor, value)) return;
            OnPropertyChanged(nameof(IsEditing));
            OnPropertyChanged(nameof(IsNotEditing));
            OnPropertyChanged(nameof(ShowDetail));
            OnPropertyChanged(nameof(ShowDetailEmptyState));
            CommandManager.InvalidateRequerySuggested();
        }
    }

    public bool IsEditing => Editor is not null;
    public bool IsNotEditing => Editor is null;
    public bool ShowDetail => !IsEditing && SelectedEntry is not null;
    public bool ShowDetailEmptyState => !IsEditing && SelectedEntry is null;

    public ConfirmDialogViewModel? Dialog
    {
        get => _dialog;
        private set
        {
            if (SetProperty(ref _dialog, value)) CommandManager.InvalidateRequerySuggested();
        }
    }

    public int VisibleCount => _entriesView.Count;
    public bool HasVisibleEntries => VisibleCount > 0;
    public string VisibleCountText => VisibleCount == 1 ? "1 elemento" : $"{VisibleCount} elementos";

    public string EmptyTitle => Entries.Count == 0
        ? "Tu bóveda está vacía"
        : !string.IsNullOrWhiteSpace(SearchText) ? "Sin resultados"
        : SelectedNav.Kind == NavKind.Security ? "¡Todo en orden!"
        : SelectedNav.Kind == NavKind.Favorites ? "Aún no tienes favoritos"
        : "No hay entradas aquí";

    public string EmptySubtitle => Entries.Count == 0
        ? "Agrega tu primera contraseña con «Nueva entrada» (Ctrl+N)."
        : !string.IsNullOrWhiteSpace(SearchText) ? $"Nada coincide con «{SearchText.Trim()}»."
        : SelectedNav.Kind == NavKind.Security ? "No encontramos contraseñas débiles, repetidas ni antiguas."
        : SelectedNav.Kind == NavKind.Favorites ? "Marca una entrada con la estrella para tenerla a mano."
        : "Crea una entrada nueva en esta categoría.";

    // Revisión de seguridad
    public int SecurityScore => _report.Score;
    public int WeakCount => _report.WeakCount;
    public int ReusedCount => _report.ReusedCount;
    public int OldCount => _report.OldCount;
    public StrengthResult SecurityScoreAsStrength =>
        StrengthResult.FromEntropy(_report.Score switch { >= 90 => 90, >= 70 => 70, >= 50 => 50, >= 30 => 35, _ => 10 });

    // Notificaciones
    public string? ToastMessage
    {
        get => _toastMessage;
        private set => SetProperty(ref _toastMessage, value);
    }

    public bool ToastIsError
    {
        get => _toastIsError;
        private set => SetProperty(ref _toastIsError, value);
    }

    public bool IsToastVisible
    {
        get => _isToastVisible;
        private set => SetProperty(ref _isToastVisible, value);
    }

    public string? ClipboardStatus
    {
        get => _clipboardStatus;
        private set => SetProperty(ref _clipboardStatus, value);
    }

    // ---------------------------------------------------------------- Comandos

    public ICommand NewEntryCommand { get; }
    public ICommand EditEntryCommand { get; }
    public ICommand DeleteEntryCommand { get; }
    public ICommand ToggleFavoriteCommand { get; }
    public ICommand CopyUsernameCommand { get; }
    public ICommand CopyPasswordCommand { get; }
    public ICommand CopyUrlCommand { get; }
    public ICommand CopyHistoryPasswordCommand { get; }
    public ICommand OpenUrlCommand { get; }
    public ICommand ToggleRevealCommand { get; }
    public ICommand SaveEditorCommand { get; }
    public ICommand CancelEditorCommand { get; }
    public ICommand LockCommand { get; }
    public ICommand ShowGeneratorCommand { get; }
    public ICommand EscapeCommand { get; }
    public ICommand ClearSearchCommand { get; }

    // ---------------------------------------------------------------- Lógica

    private static IEnumerable<NavItemViewModel> BuildNavigation()
    {
        yield return new NavItemViewModel(NavKind.All, "Todos los elementos", "", GroupVault);
        yield return new NavItemViewModel(NavKind.Favorites, "Favoritos", "", GroupVault);
        foreach (var category in Categories.All)
            yield return new NavItemViewModel(NavKind.Category, category.Label, category.Glyph, GroupCategories, category.Category);
        yield return new NavItemViewModel(NavKind.Security, "Revisión de seguridad", "", GroupTools);
        yield return new NavItemViewModel(NavKind.Generator, "Generador", "", GroupTools);
        yield return new NavItemViewModel(NavKind.Settings, "Configuración", "", GroupTools);
    }

    private EntryItemViewModel? Resolve(object? parameter) => parameter as EntryItemViewModel ?? SelectedEntry;

    private bool FilterEntry(object item)
    {
        var entry = (EntryItemViewModel)item;
        var sectionMatches = SelectedNav.Kind switch
        {
            NavKind.Favorites => entry.IsFavorite,
            NavKind.Category => entry.Category == SelectedNav.Category,
            NavKind.Security => entry.Issues.HasAny,
            _ => true,
        };
        if (!sectionMatches) return false;

        var query = SearchText.Trim();
        if (query.Length == 0) return true;

        // Búsqueda sin distinguir mayúsculas ni acentos ("contrasena" encuentra "contraseña").
        var compare = CultureInfo.CurrentCulture.CompareInfo;
        const CompareOptions options = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace;
        return compare.IndexOf(entry.Title, query, options) >= 0
            || compare.IndexOf(entry.Username, query, options) >= 0
            || compare.IndexOf(entry.Url, query, options) >= 0
            || compare.IndexOf(entry.Notes, query, options) >= 0;
    }

    private void RefreshView()
    {
        _entriesView.Refresh();
        OnPropertyChanged(nameof(VisibleCount));
        OnPropertyChanged(nameof(HasVisibleEntries));
        OnPropertyChanged(nameof(VisibleCountText));
        OnPropertyChanged(nameof(EmptyTitle));
        OnPropertyChanged(nameof(EmptySubtitle));

        if (!IsEditing && (SelectedEntry is null || !_entriesView.Contains(SelectedEntry)))
            SelectedEntry = _entriesView.Cast<EntryItemViewModel>().FirstOrDefault();
    }

    private void RefreshAnalysis()
    {
        _report = SecurityAnalyzer.Analyze(_session.Data.Entries, DateTimeOffset.Now);
        foreach (var entry in Entries)
            entry.Issues = _report.For(entry.Id);

        foreach (var nav in NavItems)
        {
            nav.Count = nav.Kind switch
            {
                NavKind.All => Entries.Count,
                NavKind.Favorites => Entries.Count(e => e.IsFavorite),
                NavKind.Category => Entries.Count(e => e.Category == nav.Category),
                NavKind.Security => Entries.Count(e => e.Issues.HasAny),
                _ => 0,
            };
        }

        OnPropertyChanged(nameof(SecurityScore));
        OnPropertyChanged(nameof(WeakCount));
        OnPropertyChanged(nameof(ReusedCount));
        OnPropertyChanged(nameof(OldCount));
        OnPropertyChanged(nameof(SecurityScoreAsStrength));
    }

    private void SelectNav(NavKind kind) => SelectedNav = NavItems.First(n => n.Kind == kind);

    private void NewEntry()
    {
        if (IsEditing) return;
        var defaultCategory = SelectedNav.Kind == NavKind.Category && SelectedNav.Category is { } c ? c : EntryCategory.Web;
        if (!IsEntriesPage) SelectNav(NavKind.All);
        Editor = new EntryEditorViewModel(null, defaultCategory, Settings.Generator, OnGeneratorOptionsChanged);
    }

    private void EditEntry()
    {
        if (SelectedEntry is null || IsEditing) return;
        SelectedEntry.IsPasswordRevealed = false;
        Editor = new EntryEditorViewModel(SelectedEntry.Model, SelectedEntry.Category, Settings.Generator, OnGeneratorOptionsChanged);
    }

    private void SaveEditor()
    {
        var editor = Editor;
        if (editor is null || !editor.Validate()) return;

        var now = DateTimeOffset.Now;
        EntryItemViewModel item;
        if (editor.Existing is null)
        {
            var entry = editor.CreateEntry(now);
            _session.Data.Entries.Add(entry);
            item = new EntryItemViewModel(entry);
            Entries.Add(item);
        }
        else
        {
            editor.ApplyTo(editor.Existing, now);
            item = Entries.First(e => ReferenceEquals(e.Model, editor.Existing));
            item.Refresh();
        }

        if (!Persist()) return;

        Editor = null;
        RefreshAnalysis();
        RefreshView();

        if (!_entriesView.Contains(item))
        {
            // Si la entrada no encaja en el filtro actual, se muestra en "Todos" para no "perderla".
            _searchText = "";
            OnPropertyChanged(nameof(SearchText));
            SelectNav(NavKind.All);
        }

        SelectedEntry = item;
        ShowToast(editor.IsNew ? "Entrada creada y cifrada." : "Cambios guardados.");
    }

    private void CancelEditor()
    {
        if (Editor is null) return;
        if (!Editor.IsDirty)
        {
            Editor = null;
            return;
        }

        Dialog = new ConfirmDialogViewModel(
            "Descartar cambios",
            "Tienes cambios sin guardar en esta entrada. ¿Quieres descartarlos?",
            "Descartar",
            isDanger: true,
            onConfirm: () => Editor = null,
            onClose: () => Dialog = null);
    }

    private void DeleteEntry(EntryItemViewModel? entry)
    {
        if (entry is null) return;
        Dialog = new ConfirmDialogViewModel(
            "Eliminar entrada",
            $"¿Eliminar «{entry.Title}»? Esta acción no se puede deshacer.",
            "Eliminar",
            isDanger: true,
            onConfirm: () =>
            {
                var index = _entriesView.IndexOf(entry);
                _session.Data.Entries.Remove(entry.Model);
                Entries.Remove(entry);
                if (!Persist()) return;

                RefreshAnalysis();
                _entriesView.Refresh();
                var next = _entriesView.Cast<EntryItemViewModel>().ElementAtOrDefault(Math.Max(0, Math.Min(index, _entriesView.Count - 1)));
                SelectedEntry = next;
                RefreshView();
                ShowToast($"«{entry.Title}» eliminada.");
            },
            onClose: () => Dialog = null);
    }

    private void ToggleFavorite(EntryItemViewModel? entry)
    {
        if (entry is null) return;
        entry.Model.IsFavorite = !entry.Model.IsFavorite;
        entry.Refresh();
        if (!Persist()) return;
        RefreshAnalysis();
        RefreshView();
    }

    private void CopyToClipboard(string? text, string label)
    {
        if (string.IsNullOrEmpty(text)) return;
        var seconds = Settings.ClipboardClearSeconds;
        if (_clipboard.CopySecret(text, seconds))
            ShowToast(seconds > 0 ? $"{label} copiado · se borrará en {seconds} s" : $"{label} copiado");
        else
            ShowToast("No se pudo acceder al portapapeles. Intenta de nuevo.", isError: true);
    }

    private void OpenUrl(EntryItemViewModel? entry)
    {
        if (entry is null || !entry.HasUrl) return;
        var raw = entry.Url.Trim();
        if (!raw.Contains("://", StringComparison.Ordinal)) raw = "https://" + raw;

        // Solo http/https: evita que una URL guardada lance programas o esquemas arbitrarios.
        if (!Uri.TryCreate(raw, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
        {
            ShowToast("La dirección no es un sitio web válido (http/https).", isError: true);
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            ShowToast("No se pudo abrir el navegador: " + ex.Message, isError: true);
        }
    }

    private void OnEscape()
    {
        if (Dialog is not null) Dialog = null;
        else if (Editor is { IsGeneratorOpen: true } editor) editor.IsGeneratorOpen = false;
        else if (IsEditing) CancelEditor();
        else if (SearchText.Length > 0) SearchText = "";
        else if (SelectedEntry is { IsPasswordRevealed: true } entry) entry.IsPasswordRevealed = false;
    }

    private void OnGeneratorOptionsChanged(PasswordGeneratorOptions options)
    {
        _session.Data.Settings.Generator = options;
        ScheduleSave();
    }

    private void OnSettingsChanged(VaultSettings settings)
    {
        ScheduleSave();
        _applySettings(settings);
    }

    private void OnClipboardCountdown(object? sender, int seconds) =>
        ClipboardStatus = seconds > 0 ? $"El portapapeles se limpiará en {seconds} s" : null;

    private void ScheduleSave()
    {
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    private bool Persist()
    {
        if (_disposed || _session.IsDisposed) return false;
        try
        {
            _session.Save();
            return true;
        }
        catch (VaultException ex)
        {
            ShowToast(ex.Message, isError: true);
            return false;
        }
    }

    public void ShowToast(string message, bool isError = false)
    {
        ToastMessage = message;
        ToastIsError = isError;
        IsToastVisible = true;
        _toastTimer.Stop();
        _toastTimer.Start();
    }

    public void Dispose()
    {
        if (_disposed) return;

        if (_saveTimer.IsEnabled)
        {
            _saveTimer.Stop();
            Persist();
        }

        _disposed = true;
        _toastTimer.Stop();
        _clipboard.CountdownChanged -= OnClipboardCountdown;
        Editor = null;
        Dialog = null;
        SelectedEntry = null;
        Entries.Clear();
        _session.Dispose();
    }

    private sealed class EntryComparer : System.Collections.IComparer
    {
        public int Compare(object? x, object? y) =>
            string.Compare((x as EntryItemViewModel)?.Title, (y as EntryItemViewModel)?.Title, CultureInfo.CurrentCulture, CompareOptions.IgnoreCase);
    }
}
