using CommunityToolkit.Mvvm.Input;

namespace poligon_pezeglądarka_grafiki.ViewModel;

/// <summary>Zamknięcie bez wyboru zawsze oznacza anulowanie.</summary>
internal enum DialogChoice { Cancel, Accept, Discard }

/// <summary>Treść i polecenia wspólnego okna potwierdzeń oraz komunikatów.</summary>
internal sealed partial class DialogViewModel(string title, string message, string? action = null,
    bool destructive = false, bool allowDiscard = false, bool error = false)
{
    public string Title { get; } = title;
    public string Message { get; } = message;
    public string? ActionLabel { get; } = action;
    public bool CanAccept => ActionLabel != null;
    public bool CanDiscard { get; } = allowDiscard;
    public bool Destructive { get; } = destructive;
    public string CancelLabel => CanAccept ? "Anuluj" : "Zamknij";
    public string Icon => Destructive || error ? "AlertOutline" : "InformationOutline";
    public string Category => error ? "BŁĄD" : Destructive ? "UWAGA" : CanAccept ? "POTWIERDZENIE" : "INFORMACJA";

    /// <summary>Widok kończy sesję po odebraniu decyzji.</summary>
    internal event Action<DialogChoice>? Completed;

    [RelayCommand(CanExecute = nameof(CanAccept))]
    private void Accept() => Completed?.Invoke(DialogChoice.Accept);

    [RelayCommand(CanExecute = nameof(CanDiscard))]
    private void Discard() => Completed?.Invoke(DialogChoice.Discard);

    [RelayCommand]
    private void Cancel() => Completed?.Invoke(DialogChoice.Cancel);
}
