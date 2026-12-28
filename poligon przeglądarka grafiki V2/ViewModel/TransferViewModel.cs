using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using poligon_pezeglądarka_grafiki.Services;

namespace poligon_pezeglądarka_grafiki.ViewModel;

/// <summary>Udostępnia postęp i sterowanie bieżącym transferem do zamknięcia okna.</summary>
internal sealed partial class TransferViewModel(TransferSession session) : ObservableObject
{
    private CancellationTokenSource? cancellation;
    internal bool AutoClose { get; private set; }
    public string Destination => session.Target;
    [ObservableProperty] private string title = Txt.Get(session.Copy ? "Message.CopyingFiles" : "Message.MovingFiles");
    [ObservableProperty] private string current = "";
    [ObservableProperty] private string status = "";
    [ObservableProperty] private string errors = "";
    [ObservableProperty] private double percent;
    [ObservableProperty] private bool busy;
    [ObservableProperty] private bool canUndo;
    [ObservableProperty] private bool canCancel;

    [RelayCommand]
    internal void Cancel()
    {
        if (!CanCancel) return;
        CanCancel = false;
        Status = Txt.Get("Message.Cancelling");
        cancellation?.Cancel();
    }

    [RelayCommand]
    private Task UndoAsync() => CanUndo ? RunAsync(true) : Task.CompletedTask;

    /// <summary>Ogranicza liczbę odświeżeń interfejsu przy tysiącach małych plików.</summary>
    internal async Task RunAsync(bool undo = false)
    {
        if (Busy) return;
        AutoClose = false;
        using var source = new CancellationTokenSource();
        cancellation = source;
        Busy = CanCancel = true;
        CanUndo = false;
        if (undo) Title = Txt.Get("UI.Undo");
        Percent = 0;
        Errors = Current = "";
        Status = Txt.Get("Message.TransferHint");
        int before = session.Changes.Count;
        var progress = new Progress<(string Path, double Value)>(p =>
        {
            if (cancellation != source) return;
            Current = p.Path;
            Percent = p.Value;
        });
        try
        {
            long next = 0;
            await Task.Run(() => session.Run(undo, source.Token, (path, value) =>
            {
                if (Environment.TickCount64 < next && value < 100) return;
                next = Environment.TickCount64 + 60;
                ((IProgress<(string, double)>)progress).Report((path, value));
            }));
            Percent = 100;
            Status = "";
            AutoClose = !undo && !source.IsCancellationRequested && session.Errors.Count == 0;
        }
        catch (OperationCanceledException) { Status = Txt.Get("UI.Cancelled") + " "; }
        catch (Exception ex) { session.Errors.Add(ex.Message); Status = ""; }
        finally
        {
            cancellation = null;
            Current = "";
            Status += undo ? Txt.Get("Message.Undone0", before - session.Changes.Count)
                : Txt.Get("Message.TransferDone", session.Changes.Count);
            Errors = string.Join(Environment.NewLine, session.Errors);
            Busy = CanCancel = false;
            CanUndo = session.Changes.Count > 0;
        }
    }
}
