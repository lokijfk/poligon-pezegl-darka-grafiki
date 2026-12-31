using CommunityToolkit.Mvvm.Input;

namespace poligon_pezeglądarka_grafiki.ViewModel;

/// <summary>Zamknięcie bez wyboru zawsze oznacza anulowanie.</summary>
internal enum DialogChoice { Cancel, Accept, Discard }

/// <summary>Treść i polecenia wspólnego okna potwierdzeń oraz komunikatów.</summary>
internal sealed partial class DialogViewModel(string title, string message, string? action = null,
    bool destructive = false, bool allowDiscard = false, bool error = false, string? alternative = null)
{
    public string Title { get; } = title;
    public string Message { get; } = message;
    public string? ActionLabel { get; } = action;
    public bool CanAccept => ActionLabel != null;
    public bool CanDiscard { get; } = allowDiscard || alternative != null;
    public string AlternativeLabel => alternative ?? Txt.Get("UI.DiscardChanges");
    public bool Destructive { get; } = destructive;
    public string CancelLabel => CanAccept ? Txt.Get("Message.Cancel") : Txt.Get("UI.Close");
    public string Icon => Destructive || error ? "AlertOutline" : "InformationOutline";
    public string Category => error ? Txt.Get("Message.ErrorCategory") : Destructive ? Txt.Get("UI.Warning") : CanAccept ? Txt.Get("UI.Confirm") : Txt.Get("UI.Notice");

    /// <summary>Widok kończy sesję po odebraniu decyzji.</summary>
    internal event Action<DialogChoice>? Completed;

    [RelayCommand(CanExecute = nameof(CanAccept))]
    private void Accept() => Completed?.Invoke(DialogChoice.Accept);

    [RelayCommand(CanExecute = nameof(CanDiscard))]
    private void Discard() => Completed?.Invoke(DialogChoice.Discard);

    [RelayCommand]
    private void Cancel() => Completed?.Invoke(DialogChoice.Cancel);
}
