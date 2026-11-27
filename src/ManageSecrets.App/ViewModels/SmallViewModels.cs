using System.Windows.Input;
using ManageSecrets.App.Mvvm;
using ManageSecrets.Core.Models;

namespace ManageSecrets.App.ViewModels;

public enum NavKind
{
    All,
    Favorites,
    Category,
    Security,
    Generator,
    Settings,
}

public sealed class NavItemViewModel : ObservableObject
{
    private int _count;

    public NavItemViewModel(NavKind kind, string title, string glyph, string group, EntryCategory? category = null)
    {
        Kind = kind;
        Title = title;
        Glyph = glyph;
        Group = group;
        Category = category;
    }

    public NavKind Kind { get; }
    public string Title { get; }
    public string Glyph { get; }
    public string Group { get; }
    public EntryCategory? Category { get; }

    public bool ShowCount => Kind is not (NavKind.Generator or NavKind.Settings);

    public bool IsAlert => Kind == NavKind.Security && Count > 0;

    public int Count
    {
        get => _count;
        set
        {
            if (SetProperty(ref _count, value)) OnPropertyChanged(nameof(IsAlert));
        }
    }
}

public sealed record Choice<T>(T Value, string Label);

public sealed class ConfirmDialogViewModel
{
    public ConfirmDialogViewModel(string title, string message, string confirmText, bool isDanger, Action onConfirm, Action onClose)
    {
        Title = title;
        Message = message;
        ConfirmText = confirmText;
        IsDanger = isDanger;
        ConfirmCommand = new RelayCommand(() =>
        {
            onClose();
            onConfirm();
        });
        CancelCommand = new RelayCommand(onClose);
    }

    public string Title { get; }
    public string Message { get; }
    public string ConfirmText { get; }
    public bool IsDanger { get; }
    public ICommand ConfirmCommand { get; }
    public ICommand CancelCommand { get; }
}
